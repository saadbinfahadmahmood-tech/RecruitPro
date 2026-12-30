using System.Text.Json;
using System.Threading.Channels;
using Recruit_Pro.Data_Access_Layer;
using Recruit_Pro.Models;
using Recruit_Pro.Models.enums__for_handling_lookups_;

namespace Recruit_Pro.Business_Logic_Layer;

public sealed class ScreeningRuns(IServiceScopeFactory scopes, ILogger<ScreeningRuns> logger) : BackgroundService
{
    private const int MaxActiveRuns = 40;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan Retention = TimeSpan.FromHours(1);

    private sealed class Job(Guid id, string owner, Advertisement advertisement, IReadOnlyList<Application> applications)
    {
        public Guid Id { get; } = id;
        public string Owner { get; } = owner;
        public Advertisement Advertisement { get; } = advertisement;
        public IReadOnlyList<Application> Applications { get; } = applications;
        public ScreeningRunProgress Progress { get; set; } =
            new("queued", applications.Count, 0, 0, 0, 0, "Waiting for Intelligent Screening to start.");
        public DateTimeOffset? FinishedAt { get; set; }
        public bool PauseRequested { get; set; }
        public bool Active { get; set; }
        public bool Enqueued { get; set; }
    }

    private readonly object _gate = new();
    private readonly Dictionary<Guid, Job> _jobs = [];
    private readonly Channel<Job> _queue = Channel.CreateUnbounded<Job>(new UnboundedChannelOptions { SingleReader = true });

    public bool TryStart(string owner, Advertisement advertisement, IReadOnlyList<Application> applications,
        out Guid runId, out string? error)
    {
        lock (_gate)
        {
            Prune();
            var active = _jobs.Values.FirstOrDefault(job =>
                job.Advertisement.advertisement_id == advertisement.advertisement_id && !job.Progress.Finished);
            if (active != null)
            {
                if (active.Owner == owner)
                {
                    runId = active.Id;
                    error = null;
                    return true;
                }

                runId = default;
                error = "Intelligent Screening is already running for this advertisement.";
                return false;
            }
            if (_jobs.Values.Count(job => !job.Progress.Finished) >= MaxActiveRuns)
            {
                runId = default;
                error = "Intelligent Screening is busy. Try again after the queued runs finish.";
                return false;
            }

            runId = Guid.NewGuid();
            var job = new Job(runId, owner, advertisement, applications);
            _jobs.Add(runId, job);
            Enqueue(job);
            error = null;
            return true;
        }
    }

    public ScreeningRunProgress? Get(string owner, Guid id, int? advertisementId = null)
    {
        lock (_gate)
        {
            Prune();
            return _jobs.TryGetValue(id, out var job) && job.Owner == owner &&
                (advertisementId == null || job.Advertisement.advertisement_id == advertisementId)
                ? job.Progress : null;
        }
    }

    // All scheduling state is guarded by _gate. A paused job is not left blocking the worker.
    private void Enqueue(Job job)
    {
        if (job.Enqueued || job.Active || job.PauseRequested || job.Progress.Finished) return;
        job.Enqueued = true;
        _queue.Writer.TryWrite(job);
    }

    public (Guid Id, ScreeningRunProgress Progress)? GetActive(string owner, int advertisementId)
    {
        lock (_gate)
        {
            var job = _jobs.Values.FirstOrDefault(j => j.Owner == owner && j.Advertisement.advertisement_id == advertisementId && !j.Progress.Finished);
            return job == null ? null : (job.Id, job.Progress);
        }
    }

    public ScreeningRunProgress? SetPaused(string owner, Guid id, bool paused)
    {
        lock (_gate)
        {
            if (!_jobs.TryGetValue(id, out var job) || job.Owner != owner) return null;
            if (job.Progress.Finished) return job.Progress;
            job.PauseRequested = paused;
            job.Progress = job.Progress with {
                Phase = paused ? (job.Active ? "pausing" : "paused") : (job.Active ? "running" : "queued"),
                Message = paused ? (job.Active ? "Pause requested. Finishing the current application." : "Screening paused. Resume to continue.") : "Screening resumed. Waiting for the next application."
            };
            if (!paused) Enqueue(job);
            return job.Progress;
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var job in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            lock (_gate)
            {
                job.Enqueued = false;
                if (job.PauseRequested || job.Progress.Finished) continue;
                job.Active = true;
            }
            try
            {
                using var scope = scopes.CreateScope();
                await ReviewAsync(job, scope.ServiceProvider.GetRequiredService<AdvertisementScreening>(), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                logger.LogError("Intelligent Screening run {RunId} stopped ({ErrorType}).", job.Id, error.GetType().Name);
                SetProgress(job, job.Progress with { Phase = "error", Message = "Intelligent Screening stopped unexpectedly. Check the application logs before retrying." });
            }
            finally
            {
                lock (_gate)
                {
                    job.Active = false;
                    if (!job.Progress.Finished)
                    {
                        if (job.PauseRequested) job.Progress = job.Progress with { Phase = "paused", Message = "Screening paused. Resume to continue." };
                        else { job.Progress = job.Progress with { Phase = "queued", Message = "Waiting to continue screening." }; Enqueue(job); }
                    }
                }
            }
        }
    }

    private async Task ReviewAsync(Job job, AdvertisementScreening screening, CancellationToken cancellationToken)
    {
        int saved = job.Progress.Saved, failed = job.Progress.Failed, skipped = job.Progress.Skipped;
        string? lastFailure = null;
        for (int index = job.Progress.Processed; index < job.Applications.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var application = job.Applications[index];
            int processed = index + 1;
            lock (_gate)
            {
                if (job.PauseRequested) return;
                job.Progress = new("running", job.Applications.Count, index, saved, failed, skipped,
                    $"Checking application {processed} of {job.Applications.Count}…");
            }
            try
            {
                var review = await screening.ReviewAsync(job.Advertisement, application.cnic, cancellationToken);
                int updated = ApplicationDAL.SaveScreeningReview(application, job.Advertisement.hiring_criteria,
                    JsonSerializer.Serialize(review, JsonOptions));
                if (updated == 0) skipped++;
                else saved++;
            }
            catch (OllamaRequestException error)
            {
                failed++;
                lastFailure = error.Message;
                logger.LogWarning("Intelligent Screening could not review application {ApplicationId}. {Reason}",
                    application.application_id, error.Message);
                if (error.StopsRun)
                {
                    SetProgress(job, new("error", job.Applications.Count, processed, saved, failed, skipped, error.Message));
                    return;
                }
            }
            catch (MySqlConnector.MySqlException error)
            {
                logger.LogError("Intelligent Screening could not read or save application {ApplicationId} (database error {ErrorNumber}).",
                    application.application_id, error.Number);
                SetProgress(job, new("error", job.Applications.Count, processed, saved, failed + 1, skipped,
                    "A database error stopped Intelligent Screening. Check the database connection and screening migration."));
                return;
            }
            lock (_gate)
            {
                job.Progress = new(job.PauseRequested ? "pausing" : "running", job.Applications.Count, processed, saved, failed, skipped,
                    job.PauseRequested ? "Finishing pause request." : $"Checked {processed} of {job.Applications.Count} applications.");
                if (job.PauseRequested && processed < job.Applications.Count) return;
            }
        }

        string message = failed == 0
            ? skipped == 0 ? "Intelligent Screening completed." : "Some applications or hiring criteria changed while screening was running."
            : lastFailure ?? "Some applications could not be reviewed.";
        SetProgress(job, new(failed == job.Applications.Count ? "error" : "complete",
            job.Applications.Count, job.Applications.Count, saved, failed, skipped, message));
    }

    private void SetProgress(Job job, ScreeningRunProgress progress)
    {
        lock (_gate)
        {
            job.Progress = progress;
            if (progress.Finished) job.FinishedAt = DateTimeOffset.UtcNow;
        }
    }

    private void Prune()
    {
        var cutoff = DateTimeOffset.UtcNow - Retention;
        foreach (var id in _jobs.Where(pair => pair.Value.FinishedAt < cutoff).Select(pair => pair.Key).ToList())
            _jobs.Remove(id);
    }
}
