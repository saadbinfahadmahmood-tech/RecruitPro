const menuButton = document.querySelector('#menuBtn');
const sidebar = document.querySelector('#sidebar');

if (menuButton && sidebar) {
    const closeButton = document.querySelector('#closeBtn');
    const scrim = document.querySelector('#sidebarScrim');
    const main = document.querySelector('.main-content');
    const mobile = window.matchMedia('(max-width: 820px)');
    let desktopOpen = false;
    let mobileOpen = false;

    function updateNavigation() {
        const open = mobile.matches ? mobileOpen : desktopOpen;
        sidebar.inert = !open;
        sidebar.closest('.container').classList.toggle('collapsed', !open);
        sidebar.classList.toggle('hide', !open);
        sidebar.classList.toggle('mobile-open', mobile.matches && open);
        menuButton.setAttribute('aria-expanded', String(open));
        scrim.hidden = !mobile.matches;
        scrim.classList.toggle('visible', mobile.matches && open);
        main.inert = mobile.matches && open;
        document.body.classList.toggle('navigation-open', mobile.matches && open);
    }

    function closeNavigation() {
        if (mobile.matches) mobileOpen = false;
        else desktopOpen = false;
        updateNavigation();
        menuButton.focus();
    }

    menuButton.addEventListener('click', () => {
        if (mobile.matches) mobileOpen = !mobileOpen;
        else desktopOpen = !desktopOpen;
        updateNavigation();
        if (mobileOpen && mobile.matches) closeButton.focus({ preventScroll:true });
    });
    closeButton.addEventListener('click', closeNavigation);
    scrim.addEventListener('click', closeNavigation);
    document.addEventListener('keydown', event => {
        if (!mobileOpen && !sidebar.contains(event.target)) return;
        if (event.key === 'Tab' && mobileOpen) {
            const last = sidebar.querySelector('nav a:last-child');
            const first = sidebar.querySelector('a');
            if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last.focus(); }
            else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first.focus(); }
        }
        if (event.key === 'Escape') closeNavigation();
    });
    mobile.addEventListener('change', () => {
        const restoreFocus = sidebar.contains(document.activeElement) && mobile.matches;
        mobileOpen = false;
        updateNavigation();
        if (restoreFocus) menuButton.focus();
    });
    window.addEventListener('pageshow', event => {
        if (!event.persisted) return;
        desktopOpen = false;
        mobileOpen = false;
        updateNavigation();
    });
    updateNavigation();
}

for (const button of document.querySelectorAll('[data-dismiss-notice]')) {
    button.hidden = false;
    button.addEventListener('click', () => button.closest('.notice').remove());
}

// Asynchronous application-styled confirmations for client-side actions.
// The dialog uses textContent for all user-derived text and resolves false on Escape.
let actionDialog;
function askActionConfirmation(title, message, actionLabel, danger = false) {
    if (!actionDialog) {
        actionDialog = document.createElement('dialog');
        actionDialog.className = 'confirm-dialog action-confirm-dialog';
        actionDialog.id = 'actionConfirmDialog';
        actionDialog.setAttribute('aria-labelledby', 'actionConfirmTitle');
        actionDialog.setAttribute('aria-describedby', 'actionConfirmMessage');
        actionDialog.innerHTML = `<form method="dialog"><span class="dialog-kicker">REVIEW ACTION</span><h2 id="actionConfirmTitle"></h2><p id="actionConfirmMessage"></p><div class="confirm-actions"><button type="submit" value="cancel" class="btn btn-secondary" autofocus>Cancel</button><button type="submit" value="confirm" class="btn btn-primary" data-action-accept>Continue</button></div></form>`;
        document.body.append(actionDialog);
    }
    if (actionDialog.open) return Promise.resolve(false);
    actionDialog.querySelector('#actionConfirmTitle').textContent = title;
    actionDialog.querySelector('#actionConfirmMessage').textContent = message;
    const accept = actionDialog.querySelector('[data-action-accept]');
    accept.textContent = actionLabel;
    accept.className = 'btn ' + (danger ? 'btn-danger' : 'btn-primary');
    actionDialog.returnValue = '';
    return new Promise(resolve => {
        actionDialog.addEventListener('close', () => resolve(actionDialog.returnValue === 'confirm'), { once: true });
        actionDialog.showModal();
    });
}

const confirmDialog = document.querySelector('#confirmDialog');
if (confirmDialog) {
    const description = document.querySelector('#confirmDescription');
    const confirmAction = document.querySelector('#confirmAction');
    let pending;
    let confirming = false;
    let decisionSubmitted = false;
    window.addEventListener('pageshow', () => { decisionSubmitted = false; });
    for (const reason of document.querySelectorAll('form[data-person] [name=reason]')) {
        reason.addEventListener('input', () => {
            reason.setCustomValidity(reason.value && !reason.value.trim() ? 'Enter a reason for this reversal.' : '');
        });
    }

    function showConfirmation(trigger, action, label) {
        description.textContent = trigger.dataset.confirm;
        document.querySelector('#confirmTitle').textContent = trigger.dataset.confirmTitle || 'Confirm action';
        if (trigger.hasAttribute('data-person')) {
            const data = new FormData(trigger);
            const current = data.get('expectedDecision');
            const proposed = current ? (current === 'Hired' ? 'Rejected' : 'Hired') : data.get('decision');
            description.textContent = trigger.dataset.person + ' · Application ID ' + data.get('applicationId') +
                '\n' + (current || 'Undecided') + ' → ' + proposed +
                (current ? '\nThe required reason and reversal will be recorded in the audit log.' :
                    '\nThis hiring decision will be recorded in the audit log.');
        }
        confirmAction.textContent = trigger.dataset.confirmAction || label || 'Continue';
        confirmAction.classList.toggle('btn-danger', /^(delete|remove|blacklist)/i.test(confirmAction.textContent));
        confirmAction.classList.toggle('btn-primary', !confirmAction.classList.contains('btn-danger'));
        pending = action;
        confirmDialog.returnValue = '';
        confirmDialog.showModal();
    }

    confirmDialog.addEventListener('close', () => {
        const action = pending;
        pending = undefined;
        if (confirmDialog.returnValue !== 'confirm' || !action) return;
        confirming = true;
        try {
            action();
        } finally {
            confirming = false;
        }
    });

    document.addEventListener('submit', event => {
        const form = event.target;
        if (form.hasAttribute('data-person')) {
            if (decisionSubmitted) {
                event.preventDefault();
                return;
            }
            if (confirming) decisionSubmitted = true;
        }
        if (confirming) return;
        const button = event.submitter;
        const trigger = button?.matches('[data-confirm]') ? button : form.closest('[data-confirm]');
        if (!trigger) return;
        event.preventDefault();
        showConfirmation(trigger, () => form.requestSubmit(button || undefined), button?.textContent.trim());
    });

    document.addEventListener('click', event => {
        const button = event.target.closest('button[type="button"][data-confirm]');
        if (!button || confirming) return;
        event.preventDefault();
        event.stopImmediatePropagation();
        showConfirmation(button, () => button.click(), button.textContent.trim());
    }, true);
}

for (const field of document.querySelectorAll('input[name="search"]')) {
    field.addEventListener('input', () => {
        const url = new URL(location.href);
        if (!field.value.trim() && url.searchParams.get('search')) {
            url.searchParams.delete('search');
            url.searchParams.delete('page');
            location.assign(url);
        }
    });
}

const normalizeSearch = value => value.normalize('NFD').replace(/\p{Diacritic}/gu, '').trim().toLowerCase();

for (const panel of document.querySelectorAll('[data-selection-table]')) {
    const search = panel.querySelector('[data-selection-search]');
    if (!search) continue;

    const selectVisible = panel.querySelector('[data-select-visible]');
    const counter = panel.querySelector('[data-selection-count]');
    const empty = panel.querySelector('[data-selection-empty]');
    const rows = [...panel.querySelectorAll('[data-selection-row]')].map(row => ({
        row,
        text: normalizeSearch(row.textContent),
        checkbox: row.querySelector('input[type="checkbox"]')
    }));

    function refresh() {
        const terms = normalizeSearch(search.value).split(/\s+/);
        let visible = 0;
        let visibleSelected = 0;
        let selected = 0;

        for (const { row, text, checkbox } of rows) {
            row.hidden = !terms.every(term => text.includes(term));
            if (checkbox.checked) selected++;
            if (!row.hidden) {
                visible++;
                if (checkbox.checked) visibleSelected++;
            }
        }

        selectVisible.disabled = visible === 0;
        selectVisible.checked = visible > 0 && visibleSelected === visible;
        selectVisible.indeterminate = visibleSelected > 0 && visibleSelected < visible;
        empty.hidden = visible > 0;
        counter.textContent = [rows.length + ' available', visible + ' visible', selected + ' selected for submission',
            (selected - visibleSelected) + ' selected outside this search'].join(' · ');
        const names = panel.querySelector('[data-selected-names]');
        names.replaceChildren();
        for (const { row, checkbox } of rows) {
            if (!checkbox.checked) continue;
            const item = document.createElement('li');
            item.textContent = row.querySelector('label').textContent + ' · ' +
                (checkbox.name === 'interviewer_ids' ? 'Interviewer ID ' : 'Application ID ') + checkbox.value;
            names.append(item);
        }
        if (!selected) names.textContent = 'No selection.';
    }

    selectVisible.hidden = false;
    selectVisible.addEventListener('change', () => {
        for (const { row, checkbox } of rows) {
            if (!row.hidden) checkbox.checked = selectVisible.checked;
        }
        refresh();
    });
    panel.addEventListener('change', refresh);
    search.addEventListener('input', refresh);
    refresh();
}

for (const shortlist of document.querySelectorAll('[data-shortlist]')) {
    const search = shortlist.querySelector('[data-shortlist-search]');
    const buttons = [...shortlist.querySelectorAll('[data-filter]')];
    let rows = [...shortlist.querySelectorAll('tr[data-elig]')];
    let empty = shortlist.querySelector('[data-shortlist-empty]');
    let filter = 'all';
    const reportFilter = shortlist.querySelector('[data-report-filter]');
    const summaryDialog = shortlist.querySelector('[data-summary-dialog]');
    let busy = false;

    function refresh() {
        const terms = normalizeSearch(search.value).split(/\s+/);
        let matches = 0;
        for (const row of rows) {
            const text = normalizeSearch(row.dataset.candidateSearch + ' ' + (row.querySelector('.screen-short-remarks')?.textContent || ''));
            row.hidden = (filter !== 'all' && row.dataset.elig !== filter) || (reportFilter && reportFilter.value !== 'all' && row.dataset.report !== reportFilter.value) || !terms.every(term => text.includes(term));
            if (!row.hidden) matches++;
        }
        empty.hidden = matches > 0;
        shortlist.querySelector('[data-visible-count]').textContent = ' · ' + matches + ' visible';
        for (const button of shortlist.querySelectorAll('[data-bulk]')) button.disabled = !matches || busy;
    }

    search.addEventListener('input', refresh);
    reportFilter?.addEventListener('change', refresh);
    shortlist.addEventListener('screening-reports-updated', refresh);
    shortlist.addEventListener('click', event => {
        const trigger = event.target.closest('[data-view-summary]');
        if (!trigger || !summaryDialog) return;
        const template = trigger.closest('td').querySelector('[data-summary-template]');
        if (!template) return;
        summaryDialog.querySelector('[data-summary-content]').replaceChildren(template.content.cloneNode(true));
        summaryDialog.showModal();
    });
    summaryDialog?.querySelector('[data-close-summary]').addEventListener('click', () => summaryDialog.close());
    for (const button of buttons) {
        button.addEventListener('click', () => {
            filter = button.dataset.filter;
            for (const other of buttons) {
                other.classList.toggle('btn-primary', other === button);
                other.setAttribute('aria-pressed', String(other === button));
            }
            refresh();
        });
    }
    refresh();

    // Workbooks use committed decisions, the submitted advanced rules and optional roster.
    const scope = shortlist.querySelector('#callingInterview');
    const eligible = shortlist.querySelector('[name=eligibleOnly]');
    const output = shortlist.querySelector('[data-export-count]');
    const filterForm = shortlist.querySelector('#shortlistFilters');
    const rules = () => JSON.stringify([...new FormData(filterForm)].filter(([key]) => key === 'Match' || key.startsWith('Filters[')));
    let originalRules;
    let roster = null;
    let fetching = false;
    let missing = false;
    let revision = 0;
    function describeExport() {
        const selected = scope.selectedOptions[0];
        const applied = rules() === originalRules;
        const candidates = rows.filter(row => (!eligible.checked || row.dataset.elig === '10') &&
            (!roster || roster.has(row.dataset.application)));
        const advanced = [...filterForm.querySelectorAll('[data-filter-part=Field]')].filter(field => field.value).length;
        const count = !applied ? 'Apply edited filters to preview the count' :
            fetching ? 'Checking roster…' : missing ? 'Roster count unavailable' :
            candidates.length + ' in export preview';
        output.textContent = [count, selected.textContent.trim(), eligible.checked ? 'Eligible only' : 'All HR decisions',
            advanced ? (filterForm.elements.Match.value === 'all' ? 'Match all' : 'Match any') + ' (' + advanced + ')' : 'No advanced filters'].join(' · ');
    }
    scope.addEventListener('change', async () => {
        const token = ++revision;
        roster = null;
        missing = false;
        const link = scope.selectedOptions[0].dataset.rosterUrl;
        fetching = Boolean(link);
        describeExport();
        if (!link) return;
        try {
            const response = await fetch(link, { cache: 'no-store' });
            if (response.redirected || !response.ok) throw new Error();
            const html = new DOMParser().parseFromString(await response.text(), 'text/html');
            const list = html.querySelector('[data-roster]');
            if (!list) throw new Error();
            if (token === revision) roster = new Set([...list.querySelectorAll('[data-application]')].map(r => r.dataset.application));
        } catch {
            if (token === revision) missing = true;
        } finally {
            if (token === revision) { fetching = false; describeExport(); }
        }
    });
    eligible.addEventListener('change', describeExport);
    for (const event of ['input','change','click']) filterForm.addEventListener(event, () => queueMicrotask(describeExport));
    queueMicrotask(() => {
        originalRules = rules();
        if (scope.value) scope.dispatchEvent(new Event('change'));
        else describeExport();
    });

    const edits = new Set();
    const baseline = new Map();
    const banner = shortlist.querySelector('[data-unsaved-summary]');
    const saveAll = shortlist.querySelector('[data-save-all]');
    const discard = shortlist.querySelector('[data-discard-edits]');
    const message = shortlist.querySelector('[data-save-message]');
    const fields = form => ({ eligibility: Number(form.elements.eligibility.value), comments: form.elements.comments.value, criteriaAssessment: form.elements.criteriaAssessment?.value });
    function notify(text, error = false) {
        message.hidden = false;
        message.className = 'notice ' + (error ? 'notice-error' : 'notice-success');
        message.textContent = text;
    }
    function updateControls(updateRows = false) {
        banner.textContent = edits.size ? `${edits.size} unsaved change(s) · includes hidden rows` : 'All changes saved.';
        saveAll.disabled = busy || !edits.size;
        discard.disabled = busy || !edits.size;
        if (updateRows) {
            for (const form of baseline.keys()) for (const control of form.elements) {
                if (control.matches('input:not([type=hidden]),select,textarea,button')) control.disabled = busy;
            }
            refresh();
        }
    }
    function track(form) {
        const current = fields(form), saved = baseline.get(form);
        if (current.eligibility === saved.eligibility && current.comments === saved.comments && current.criteriaAssessment === saved.criteriaAssessment) edits.delete(form);
        else edits.add(form);
        form.closest('tr').classList.toggle('dirty', edits.has(form));
    }
    function initializeRows() {
        baseline.clear(); edits.clear();
        for (const form of shortlist.querySelectorAll('.hr-decision')) baseline.set(form, fields(form));
        updateControls(true);
    }
    shortlist.addEventListener('input', event => {
        const form = event.target.form || event.target.closest('.hr-decision');
        if (form && baseline.has(form)) { track(form); updateControls(); }
    });
    shortlist.addEventListener('change', event => {
        const form = event.target.form || event.target.closest('.hr-decision');
        if (form && baseline.has(form)) { track(form); updateControls(); }
    });
    for (const button of shortlist.querySelectorAll('[data-bulk]')) button.addEventListener('click', async () => {
        if (busy) return;
        const visible = rows.filter(row => !row.hidden);
        // Rejections are not staged in bulk from an Ollama-filtered list: each one needs a human look.
        if (button.dataset.bulk === '11' && reportFilter && reportFilter.value !== 'all') { notify('Ineligible cannot be set in bulk while filtering by Ollama Status. Review each applicant.', true); return; }
        if (!visible.length || !await askActionConfirmation('Review bulk change', `Stage ${button.textContent.trim()} for ${visible.length} visible candidate(s)? Nothing is saved until you choose Save all changes.`, 'Stage changes')) return;
        if (busy) return;
        for (const row of visible) {
            const form = row.querySelector('.hr-decision');
            form.elements.eligibility.value = button.dataset.bulk;
            track(form);
        }
        updateControls();
        notify(`Staged decisions for ${visible.length} visible candidate(s). Save all changes to commit.`);
    });
    discard.addEventListener('click', async () => {
        if (busy || !await askActionConfirmation('Discard unsaved changes?', 'Your saved decisions will stay unchanged. All unsaved edits on this page, including hidden rows, will be discarded.', 'Discard changes', true)) return;
        if (busy) return;
        for (const form of [...edits]) {
            const saved = baseline.get(form);
            form.elements.eligibility.value = saved.eligibility;
            form.elements.comments.value = saved.comments;
            if (form.elements.criteriaAssessment) form.elements.criteriaAssessment.value = saved.criteriaAssessment;
            track(form);
        }
        updateControls(); notify('Unsaved changes discarded.');
    });
    async function save(forms) {
        if (busy || !forms.length) return;
        if (forms.some(form => !form.reportValidity())) return;
        const token = forms[0].querySelector('[name=__RequestVerificationToken]').value;
        const payload = { advertisementId: Number(forms[0].elements.advertisementId.value), edits: forms.map(form => ({
            applicationId: Number(form.elements.applicationId.value), ...fields(form),
            expectedEligibility: baseline.get(form).eligibility, expectedComments: baseline.get(form).comments,
            expectedCriteriaReview: form.elements.expectedCriteriaReview?.value, criteriaHash: form.elements.criteriaHash?.value
        })) };
        busy = true; updateControls(true); notify('Saving decisions…');
        try {
            const response = await fetch(shortlist.dataset.saveUrl, { method: 'POST', headers: { 'Content-Type': 'application/json', 'RequestVerificationToken': token, Accept: 'application/json' }, body: JSON.stringify(payload) });
            if (response.redirected) throw new Error('Session expired. Sign in again before saving.');
            const result = await response.json().catch(() => ({}));
            if (!response.ok || result.saved !== forms.length) throw new Error(result.message || 'Save could not be confirmed. Your edits are still here.');
            for (const form of forms) {
                const value = fields(form), row = form.closest('tr'), badge = row.querySelector('[data-saved-eligibility], td .badge');
                baseline.set(form, value); row.dataset.elig = String(value.eligibility);
                if (form.elements.criteriaAssessment) {
                    row.dataset.hr = value.criteriaAssessment;
                    const chip = row.querySelector('[data-criteria-status]');
                    if (chip) {
                        chip.dataset.state = value.criteriaAssessment;
                        chip.querySelector('[data-criteria-label]').textContent = {meets:'Met',does_not_meet:'Not met',review:'Needs review',unreviewed:'Pending'}[value.criteriaAssessment] || 'Pending';
                    }
                    form.elements.expectedCriteriaReview.value = value.criteriaAssessment === 'unreviewed' ? '' : form.elements.criteriaHash.value + ':' + value.criteriaAssessment;
                }
                badge.textContent = {10:'Eligible',11:'Ineligible',12:'Pending review'}[value.eligibility];
                badge.className = 'badge ' + {10:'badge-success',11:'badge-danger',12:'badge-warning'}[value.eligibility];
                track(form);
            }
            notify(`${result.saved} decision(s) saved.`); describeExport();
        } catch (error) { notify(error.message || 'Save failed. Changes retained.', true); }
        finally { busy = false; updateControls(true); }
    }
    saveAll.addEventListener('click', () => save([...edits]));
    shortlist.addEventListener('submit', event => {
        if (!event.target.matches('.hr-decision')) return;
        event.preventDefault(); save([event.target]);
    });
    async function applyFilters(clear = false) {
        if (busy) return;
        if (edits.size) { notify('Save or discard unsaved decisions before changing advanced filters.', true); return; }
        const data = new FormData(filterForm);
        const submittedRules = rules();
        if (clear) for (const key of [...data.keys()]) if (key.startsWith('Filters[') || key.startsWith('SortLevels[') || ['Match','SortField','SortDirection','SortValue'].includes(key)) data.delete(key);
        busy = true; updateControls(true); notify('Loading matching candidates…');
        try {
            const response = await fetch(filterForm.action, { method:'POST', body:data });
            if (!response.ok || response.redirected) throw new Error('Could not load filters. Check your session.');
            const html = new DOMParser().parseFromString(await response.text(), 'text/html');
            const incoming = html.querySelector('[data-shortlist]');
            const error = html.querySelector('.notice-error');
            if (!incoming || error) throw new Error(error?.textContent.trim() || 'Could not load filtered candidates.');
            shortlist.querySelector('tbody').replaceChildren(...incoming.querySelector('tbody').children);
            shortlist.querySelector('.screen-result-count').replaceChildren(...incoming.querySelector('.screen-result-count').childNodes);
            rows = [...shortlist.querySelectorAll('tr[data-elig]')]; empty = shortlist.querySelector('[data-shortlist-empty]');
            if (clear) {
                filterForm.elements.Match.value = 'all';
                filterForm.querySelector('[data-sort-levels]')?.dispatchEvent(new Event('reset-sort-levels'));
                if (filterForm.elements.SortField) filterForm.elements.SortField.value = 'applicationId';
                if (filterForm.elements.SortDirection) filterForm.elements.SortDirection.value = 'asc';
                if (filterForm.elements.SortValue) filterForm.elements.SortValue.value = 'lowest';
                const filterRows = filterForm.querySelector('[data-filter-rows]');
                for (const row of [...filterRows.children]) row.querySelector('[data-remove-filter]').click();
            }
            if (clear) {
                search.value = ''; filter = 'all';
                if (reportFilter) reportFilter.value = 'all';

                for (const button of buttons) {
                    button.classList.toggle('btn-primary', button.dataset.filter === 'all');
                    button.setAttribute('aria-pressed', String(button.dataset.filter === 'all'));
                }
            }
            originalRules = clear ? rules() : submittedRules; initializeRows(); describeExport(); notify('Candidate list updated.');
        } catch (error) { notify(error.message, true); }
        finally { busy = false; updateControls(true); }
    }
    filterForm.addEventListener('submit', event => {
        if (event.submitter?.hasAttribute('formaction')) return; // normal download
        event.preventDefault(); applyFilters();
    });
    shortlist.querySelector('[data-clear-screen-filters]').addEventListener('click', event => { event.preventDefault(); applyFilters(true); });
    window.addEventListener('beforeunload', event => {
        if (edits.size || busy) { event.preventDefault(); event.returnValue = true; }
    });
    initializeRows();
}

if (typeof TomSelect === 'function') {
    const selector = 'select[data-searchable]';
    let openSelect;

    function enhanceSelect(select) {
        if (!select.isConnected || select.tomselect || select.options.length < 2) return;
        const label = select.getAttribute('aria-label') || select.labels[0]?.textContent.trim() || 'Options';
        const width = select.style.width;
        const placeholder = select.multiple ? { placeholder: `Search ${label.toLowerCase()}` } : {};
        const picker = new TomSelect(select, {
            plugins: select.multiple ? ['dropdown_input', 'remove_button'] : ['dropdown_input'],
            dropdownParent: 'body',
            ...placeholder,
            ...(select.hasAttribute('data-schedule') ? {
                // Hide the initial prompt from search results, but allow a return to the list.
                hideSelected: select.value === '0',
                onChange(value) { this.settings.hideSelected = value === '0'; },
                render: {
                    option(item, escape) {
                        const record = item.$option?.dataset;
                        if (!record?.position) {
                            const reset = select.name === 'interviewId' ? 'View interview schedule' : 'View latest advertisements';
                            return '<div>' + (item.value === '0' ? reset : escape(item.text)) + '</div>';
                        }
                        return '<div class="schedule-option"><strong>' + escape(record.position) +
                            '</strong><small>' + escape(record.when) + '</small></div>';
                    }
                }
            } : {}),
            maxOptions: null,
            refreshThrottle: 0,
            closeAfterSelect: !select.multiple,
            onDropdownOpen() {
                openSelect = this;
                placeDropdown();
            },
            onDropdownClose() {
                if (openSelect === this) openSelect = undefined;
            },
            onType() {
                placeDropdown();
            }
        });

        select.setAttribute('aria-hidden', 'true');
        picker.on('destroy', () => select.removeAttribute('aria-hidden'));
        if (width) picker.wrapper.style.width = width;
        const searchText = select.hasAttribute('data-schedule') ? 'Search by position or date' :
            'Search ' + label.replace(/\s*\(optional\)/i, '').toLowerCase();
        picker.control_input.placeholder = searchText + '…';
        picker.control_input.setAttribute('aria-label', searchText);
        picker.focus_node.setAttribute('aria-label', label);
        picker.control.querySelector('.items-placeholder')?.setAttribute('aria-label', label);
    }

    function placeDropdown() {
        if (!openSelect) return;
        const { control, dropdown, dropdown_content: results } = openSelect;
        const rect = control.getBoundingClientRect();
        const viewportWidth = document.documentElement.clientWidth;
        const viewportHeight = document.documentElement.clientHeight;
        const above = rect.top - 8;
        const below = viewportHeight - rect.bottom - 8;
        const showAbove = below < 260 && above > below;
        results.style.maxHeight = `${Math.max(50, Math.min(240, (showAbove ? above : below) - 64))}px`;
        const width = Math.min(Math.max(rect.width, 240), viewportWidth - 16);
        dropdown.style.width = `${width}px`;
        dropdown.style.left = `${window.scrollX + Math.max(8, Math.min(rect.left, viewportWidth - width - 8))}px`;
        dropdown.style.top = `${window.scrollY + (showAbove ? rect.top - dropdown.offsetHeight - 8 : rect.bottom)}px`;
    }

    document.querySelectorAll(selector).forEach(enhanceSelect);
    new MutationObserver(records => {
        for (const record of records) {
            for (const node of record.addedNodes) {
                if (!(node instanceof Element)) continue;
                if (node.matches(selector)) enhanceSelect(node);
                node.querySelectorAll(selector).forEach(enhanceSelect);
            }
            for (const node of record.removedNodes) {
                if (!(node instanceof Element) || node.isConnected) continue;
                const removed = node.matches(selector) ? [node] : node.querySelectorAll(selector);
                for (const select of removed) select.tomselect?.destroy();
            }
        }
    }).observe(document.body, { childList: true, subtree: true });

    window.addEventListener('resize', placeDropdown);
    document.addEventListener('scroll', event => {
        if (!openSelect || openSelect.dropdown.contains(event.target)) return;
        placeDropdown();
    }, { capture: true, passive: true });
}

// Multi-level sort rows: contiguous names are required by ASP.NET Core model binding.
for (const panel of document.querySelectorAll('[data-screen-filter-panel]')) {
    const levels = panel.querySelector('[data-sort-levels]');
    const add = panel.querySelector('[data-add-sort-level]');
    if (!levels || !add || !levels.firstElementChild) continue;
    const maximum = 5;
    function renumber() {
        const rows = [...levels.children];
        rows.forEach((row, index) => {
            row.querySelector('[data-sort-label]').textContent = `Level ${index + 1}`;
            for (const control of row.querySelectorAll('[data-sort-part]')) {
                control.name = `SortLevels[${index}].${control.dataset.sortPart}`;
            }
            row.querySelector('[data-remove-sort-level]').disabled = rows.length === 1;
        });
        add.disabled = rows.length >= maximum;
    }
    add.addEventListener('click', () => {
        if (levels.children.length >= maximum) return;
        const row = levels.firstElementChild.cloneNode(true);
        const field = row.querySelector('[data-sort-part=Field]');
        const used = new Set([...levels.querySelectorAll('[data-sort-part=Field]')].map(select => select.value));
        field.value = [...field.options].find(option => !used.has(option.value))?.value || 'applicationId';
        row.querySelector('[data-sort-part=Direction]').value = 'asc';
        row.querySelector('[data-sort-part=Value]').value = 'lowest';
        levels.append(row);
        renumber();
        field.focus();
    });
    levels.addEventListener('click', event => {
        const remove = event.target.closest('[data-remove-sort-level]');
        if (!remove || levels.children.length === 1) return;
        remove.closest('[data-sort-row]').remove();
        renumber();
    });
    levels.addEventListener('reset-sort-levels', () => {
        const first = levels.firstElementChild;
        levels.replaceChildren(first);
        first.querySelector('[data-sort-part=Field]').value = 'applicationId';
        first.querySelector('[data-sort-part=Direction]').value = 'asc';
        first.querySelector('[data-sort-part=Value]').value = 'lowest';
        renumber();
    });
    renumber();
}

for (const panel of document.querySelectorAll('[data-screen-filter-panel]')) {
    const rows = panel.querySelector('[data-filter-rows]');
    const template = panel.querySelector('[data-filter-template]');
    const add = panel.querySelector('[data-add-filter]');

    function updateRow(row, index) {
        const field = row.querySelector('[data-filter-part="Field"]');
        const operator = row.querySelector('[data-filter-part="Operator"]');
        const value = row.querySelector('[data-filter-part="Value"]');
        const type = field.selectedOptions[0]?.dataset.type || 'text';

        for (const option of operator.options) {
            option.disabled = option.value === 'contains' ? type !== 'text' :
                ['minimum', 'maximum'].includes(option.value) && type === 'text';
            if (option.dataset.date) option.textContent = type === 'date' ? option.dataset.date : option.dataset.text;
        }
        if (operator.selectedOptions[0]?.disabled) operator.value = type === 'text' ? 'contains' : 'equals';
        value.type = type;
        value.disabled = ['present', 'missing'].includes(operator.value);

        for (const control of [field, operator, value]) {
            control.name = `Filters[${index}].${control.dataset.filterPart}`;
        }
    }

    function refreshRows() {
        const current = [...rows.children];
        current.forEach(updateRow);
        add.disabled = current.length >= 20;
    }

    add.addEventListener('click', () => {
        if (add.disabled) return;
        rows.append(template.content.cloneNode(true));
        refreshRows();
        const field = rows.lastElementChild.querySelector('select');
        requestAnimationFrame(() => field.tomselect ? field.tomselect.focus() : field.focus());
    });

    rows.addEventListener('change', event => {
        if (event.target.matches('select')) refreshRows();
    });
    rows.addEventListener('click', event => {
        const remove = event.target.closest('[data-remove-filter]');
        if (!remove) return;
        const row = remove.closest('[data-screen-filter-row]');
        const next = row.nextElementSibling || row.previousElementSibling;
        row.remove();
        refreshRows();
        const field = next?.querySelector('select');
        if (field?.tomselect) field.tomselect.focus();
        else (field || add).focus();
    });
    refreshRows();
}

function initializeScreeningProgress(panel) {
    if (panel.dataset.initialized) return;
    panel.dataset.initialized = 'true';
    const runButton = document.querySelector('[data-run-screening] button[type=submit]');
    const refresh = panel.querySelector('[data-review-refresh]');
    let lastReviewLoad = 0, lastLoadedSaved = 0;
    async function loadReviews(event) {
        event?.preventDefault();
        if (refresh.getAttribute('aria-busy') === 'true') return false;
        lastReviewLoad = Date.now();
        refresh.setAttribute('aria-busy', 'true');
        try {
            const response = await fetch(refresh.href, {cache:'no-store'});
            if (!response.ok || response.redirected) throw new Error('Could not load latest reviews.');
            const html = new DOMParser().parseFromString(await response.text(), 'text/html');
            const incoming = new Map([...html.querySelectorAll('[data-shortlist] tr[data-application]')].map(row => [row.dataset.application, row]));
            if (!html.querySelector('[data-shortlist]')) throw new Error('Sign in again to load reviews.');
            for (const row of document.querySelectorAll('[data-shortlist] tr[data-application]')) {
                const source = incoming.get(row.dataset.application);
                if (source) {
                    for (const selector of ['.screen-evidence', '[data-screening-remarks]']) {
                        const current = row.querySelector(selector), updated = source.querySelector(selector);
                        if (current && updated) current.replaceChildren(...updated.childNodes);
                    }
                    row.dataset.report = source.dataset.report || 'pending';
                }
            }
            document.querySelector('[data-shortlist]')?.dispatchEvent(new Event('screening-reports-updated'));
            const status = panel.querySelector('[data-screening-message]');
            status.textContent = status.textContent.replace(/ Latest AI evidence loaded.*$/, '') + ' Latest AI evidence loaded; HR drafts and filters preserved.';
            return true;
        } catch (error) { panel.querySelector('[data-screening-message]').textContent = error.message; return false; }
        finally { refresh.removeAttribute('aria-busy'); }
    }
    refresh.addEventListener('click', loadReviews);
    const pause = panel.querySelector('[data-pause-screening]');
    const activePhases = ['queued','running','pausing','paused'];
    let changingPause = false;
    let pauseRevision = 0;
    function showPhase(phase) {
        panel.dataset.phase = phase;
        if (pause) {
            pause.hidden = !activePhases.includes(phase);
            pause.textContent = ['paused','pausing'].includes(phase) ? 'Resume screening' : 'Pause screening';
            pause.disabled = changingPause;
        }
        refresh.hidden = !['paused','complete','error'].includes(phase);
    }
    pause?.addEventListener('click', async () => {
        if (changingPause || !activePhases.includes(panel.dataset.phase)) return;
        changingPause = true; pauseRevision++; pause.disabled = true;
        const requested = !['paused','pausing'].includes(panel.dataset.phase);
        try {
            const token = document.querySelector('[data-run-screening] [name=__RequestVerificationToken]').value;
            const url = new URL(panel.dataset.pauseUrl, document.baseURI);
            url.searchParams.set('paused', String(requested));
            const response = await fetch(url, {method:'POST',headers:{RequestVerificationToken:token,Accept:'application/json'}});
            if (!response.ok || response.redirected) throw new Error('Could not change screening state.');
            const result = await response.json();
            showPhase(result.phase); panel.querySelector('[data-screening-message]').textContent = result.message;
            if (result.phase === 'paused') await loadReviews();
        } catch(error) { panel.querySelector('[data-screening-message]').textContent = error.message; }
        finally { changingPause = false; pause.disabled = false; }
    });
    showPhase(panel.dataset.phase);
    if (!activePhases.includes(panel.dataset.phase)) { refresh.hidden = false; return; }
    if (runButton) runButton.disabled = true;

    const bar = panel.querySelector('progress');
    const message = panel.querySelector('[data-screening-message]');
    const count = panel.querySelector('[data-screening-count]');
    const saved = panel.querySelector('[data-screening-saved]');
    const failed = panel.querySelector('[data-screening-failed]');
    const skipped = panel.querySelector('[data-screening-skipped]');
    let retries = 0;

    async function checkProgress() {
        if (!panel.isConnected) return;
        try {
            const revision = pauseRevision;
            const response = await fetch(panel.dataset.progressUrl, {
                cache: 'no-store',
                headers: { Accept: 'application/json' }
            });
            if (response.redirected || response.status === 401) {
                message.textContent = 'Sign in again to see Intelligent Screening progress.';
                if (runButton) runButton.disabled = false;
                if (pause) pause.disabled = true;
                return;
            }
            if (response.status === 404) {
                message.textContent = 'This screening run is no longer available. Load latest reviews or restart screening.';
                if (runButton) runButton.disabled = false; refresh.hidden = false;
                if (pause) pause.disabled = true;
                return;
            }
            if (!response.ok) throw new Error('Progress unavailable');

            const progress = await response.json();
            if (changingPause || revision !== pauseRevision) { window.setTimeout(checkProgress, 1200); return; }
            const previousPhase = panel.dataset.phase;
            showPhase(progress.phase);
            retries = 0;
            bar.max = progress.total;
            bar.value = progress.processed;
            message.textContent = progress.message;
            count.textContent = `${progress.processed} of ${progress.total} checked`;
            saved.textContent = progress.saved;
            failed.textContent = progress.failed;
            skipped.textContent = progress.skipped;

            if (!progress.finished && ((progress.phase === 'paused' && previousPhase !== 'paused') ||
                (progress.saved > lastLoadedSaved && Date.now() - lastReviewLoad >= 5000))) {
                if (await loadReviews()) lastLoadedSaved = progress.saved;
            }
            if (progress.finished) {
                // Always leave the review context intact, including search, filters and scroll.
                panel.dataset.phase = progress.phase;
                refresh.hidden = false;
                if (runButton) runButton.disabled = false;
                await loadReviews();
                return;
            }
        } catch {
            retries++;
            message.textContent = retries < 4
                ? 'Reconnecting to Intelligent Screening…'
                : 'Progress is unavailable. Reload this page to check the latest status.';
            if (retries >= 4) { if (runButton) runButton.disabled = false; refresh.hidden = false; return; }
        }

        window.setTimeout(checkProgress, retries > 0 ? 3000 : 1200);
    }

    checkProgress();
}
for (const panel of document.querySelectorAll('[data-screening-progress]')) initializeScreeningProgress(panel);
// The existing confirmation handler runs first; only the confirmed submission reaches fetch.
document.addEventListener('submit', async event => {
    const form = event.target;
    if (!form.matches('[data-run-screening]') || event.defaultPrevented) return;
    event.preventDefault();
    const button = form.querySelector('button[type=submit]');
    if (button.disabled) return;
    const data = new FormData(form);
    button.disabled = true;
    const previousLabel = button.textContent;
    button.textContent = 'Starting…';
    let running = false;
    try {
        const response = await fetch(form.action, {method:'POST', body:data});
        if (!response.ok) throw new Error('Could not start screening.');
        const html = new DOMParser().parseFromString(await response.text(), 'text/html');
        const panel = html.querySelector('[data-screening-progress]');
        if (!panel) throw new Error(html.querySelector('.notice-error,.notice-warning')?.textContent.trim() || 'Screening did not start. Check your session and configuration.');
        form.parentElement.querySelector('[data-run-message]')?.remove();
        document.querySelector('[data-screening-progress]')?.remove();
        form.closest('.screening-criteria').after(panel);
        running = ['queued','running','pausing','paused'].includes(panel.dataset.phase);
        initializeScreeningProgress(panel);
        if (!running) panel.querySelector('[data-review-refresh]').click();
    } catch (error) {
        let status = form.parentElement.querySelector('[data-run-message]');
        if (!status) { status = document.createElement('p'); status.dataset.runMessage = ''; status.setAttribute('role','status'); form.after(status); }
        status.textContent = error.message;
    } finally { button.textContent = previousLabel; button.disabled = running; }
});

for (const search of document.querySelectorAll('[data-candidate-search]')) {
    const listId = search.dataset.candidateSearch;
    const list = document.getElementById(listId);
    const empty = document.getElementById(listId + '-empty');
    if (!list || !empty) continue;

    const rows = [...list.querySelectorAll('[data-search-candidate]')];
    const entries = rows.map(row => ({
        row, text: row.dataset.searchCandidate.toLowerCase(),
        digits: row.dataset.searchCandidate.replace(/\D/g, '')
    }));
    const applySearch = () => {
        const terms = search.value.trim().toLowerCase().split(/\s+/).filter(Boolean);
        let matches = 0;
        for (const entry of entries) {
            const visible = terms.every(term =>
                entry.text.includes(term) || (/^\d{13}$/.test(term) && entry.digits.includes(term)));
            entry.row.hidden = !visible;
            if (visible) matches++;
        }
        search.parentElement.querySelector('[data-visible-results]').textContent = matches + ' of ' + rows.length + ' visible';
        search.dispatchEvent(new Event('resultschange'));
        empty.hidden = terms.length === 0 || matches > 0;
    };
    search.addEventListener('input', applySearch);
    applySearch();
}

for (const input of document.querySelectorAll('input[type=password]:not([name=setupKey])')) {
    const wrap = document.createElement('div');
    wrap.className = 'password-wrap';
    input.before(wrap);
    const toggle = document.createElement('button');
    toggle.type = 'button';
    toggle.className = 'password-toggle';
    toggle.innerHTML = '<svg class="icon" viewBox="0 0 24 24" aria-hidden="true"><path d="M2 12Q12-4 22 12 12 28 2 12Z"/><circle cx="12" cy="12" r="3"/><path hidden class="slash" d="m3 3 18 18"/></svg>';
    const label = input.name === 'confirm_password' ? 'confirmation password' : 'password';
    function visibility(show) {
        input.type = show ? 'text' : 'password';
        toggle.setAttribute('aria-label', (show ? 'Hide ' : 'Show ') + label);
        toggle.setAttribute('aria-pressed', String(show));
        toggle.querySelector('.slash').toggleAttribute('hidden', !show);
    }
    toggle.addEventListener('click', () => visibility(input.type === 'password'));
    visibility(false);
    wrap.append(input, toggle);
}
const errorNotice = document.querySelector('.notice-error');
if (errorNotice) {
    errorNotice.id ||= 'formErrors';
    errorNotice.tabIndex = -1;
    for (const form of document.querySelectorAll('.form,.login-form')) form.setAttribute('aria-describedby', errorNotice.id);
    errorNotice.focus();
}

// Keep the complete control group together. An undo marker holds its original position.
for (const list of document.querySelectorAll('[data-repeat]')) {
    const key = list.dataset.repeat;
    const add = document.getElementById('add-' + key);
    const template = document.getElementById(key + '-template');
    const rowTitle = row => row.querySelector('legend').textContent;
    function renumber() {
        list.querySelectorAll('fieldset').forEach((row, index) => {
            row.querySelector('legend').textContent = row.dataset.kind + ' ' + (index + 1);
            row.querySelector('[data-remove-row]').setAttribute('aria-label', 'Remove ' + rowTitle(row));
        });
    }
    renumber();
    add.addEventListener('click', () => {
        list.append(template.content.cloneNode(true));
        renumber();
        list.lastElementChild.querySelector('input').focus();
    });
    list.addEventListener('click', event => {
        const remove = event.target.closest('[data-remove-row]');
        if (!remove) return;
        const row = remove.closest('fieldset');
        for (const select of row.querySelectorAll('select[data-searchable]')) {
            const value = select.value;
            select.tomselect?.destroy();
            select.value = value;
        }
        const marker = document.createElement('div');
        marker.className = 'notice';
        marker.textContent = rowTitle(row) + ' removed. Save to apply.';
        const undo = document.createElement('button');
        undo.type = 'button';
        undo.className = 'btn btn-sm';
        undo.textContent = 'Undo';
        marker.append(undo);
        row.replaceWith(marker);
        undo.focus();
        renumber();
        undo.addEventListener('click', () => {
            marker.replaceWith(row);
            renumber();
            remove.focus();
        });
    });
}

const attendanceRows = document.getElementById('attendance-rows');
const attendanceCount = document.querySelector('[data-attendance-count]');
if (attendanceRows && attendanceCount) {
    function updateAttendanceCount() {
        let changed = 0;
        let hidden = 0;
        for (const row of attendanceRows.querySelectorAll('tr[data-search-candidate]')) {
            const dirty = row.querySelector('[name=status]').value !== row.querySelector('[name=initial_status]').value;
            row.classList.toggle('dirty', dirty);
            if (dirty) { changed++; if (row.hidden) hidden++; }
        }
        attendanceCount.textContent = changed + (changed === 1 ? ' change to save · ' : ' changes to save · ') + hidden + ' outside this search';
    }
    attendanceRows.addEventListener('change', updateAttendanceCount);
    document.querySelector('[data-candidate-search]').addEventListener('resultschange', updateAttendanceCount);
    updateAttendanceCount();
}

// Only show progress after an actual upload submission. Preserve the native submitter.
document.addEventListener('submit', event => {
    const button = event.submitter;
    if (event.defaultPrevented || !button || !event.target.querySelector('input[type=file]')) return;
    button.setAttribute('aria-busy', 'true');
    window.addEventListener('pageshow', () => button.removeAttribute('aria-busy'), { once:true });
});
