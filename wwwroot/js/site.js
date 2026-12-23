const menuButton = document.querySelector('#menuBtn');
const sidebar = document.querySelector('#sidebar');

if (menuButton && sidebar) {
    const closeButton = document.querySelector('#closeBtn');
    const scrim = document.querySelector('#sidebarScrim');
    const main = document.querySelector('.main-content');
    const mobile = window.matchMedia('(max-width: 820px)');
    let desktopOpen = true;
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
        desktopOpen = true;
        mobileOpen = false;
        updateNavigation();
    });
    updateNavigation();
}

for (const button of document.querySelectorAll('[data-dismiss-notice]')) {
    button.hidden = false;
    button.addEventListener('click', () => button.closest('.notice').remove());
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
    const rows = [...shortlist.querySelectorAll('tr[data-elig]')];
    const empty = shortlist.querySelector('[data-shortlist-empty]');
    let filter = 'all';

    function refresh() {
        const terms = normalizeSearch(search.value).split(/\s+/);
        let matches = 0;
        for (const row of rows) {
            const text = normalizeSearch(row.dataset.candidateSearch);
            row.hidden = (filter !== 'all' && row.dataset.elig !== filter) || !terms.every(term => text.includes(term));
            if (!row.hidden) matches++;
        }
        empty.hidden = matches > 0;
        shortlist.querySelector('[data-visible-count]').textContent = ' · ' + matches + ' visible';
    }

    search.addEventListener('input', refresh);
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
    const banner = shortlist.querySelector('[data-unsaved-summary]');
    for (const form of shortlist.querySelectorAll('.hr-decision')) {
        const values = () => JSON.stringify([...new FormData(form)]);
        const saved = values();
        function changed() {
            if (values() === saved) edits.delete(form);
            else edits.add(form);
            form.closest('tr').classList.toggle('dirty', edits.has(form));
            banner.hidden = !edits.size;
            banner.textContent = edits.size + (edits.size === 1 ? ' unsaved HR decision.' : ' unsaved HR decisions.') + ' Save each row separately. Leaving this page discards edits in other rows.';
        }
        form.addEventListener('input', changed);
        form.addEventListener('change', changed);
    }
    let sent;
    document.addEventListener('submit', event => {
        if (event.defaultPrevented || event.target.method === 'dialog') return;
        sent = event.target;
    });
    window.addEventListener('beforeunload', event => {
        const otherEdits = [...edits].some(form => form !== sent);
        const rulesChanged = sent !== filterForm && rules() !== originalRules;
        sent = null;
        if (otherEdits || rulesChanged) { event.preventDefault(); event.returnValue = true; }
    });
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

for (const panel of document.querySelectorAll('[data-screening-progress]')) {
    if (!['queued', 'running'].includes(panel.dataset.phase)) continue;

    const bar = panel.querySelector('progress');
    const message = panel.querySelector('[data-screening-message]');
    const count = panel.querySelector('[data-screening-count]');
    const saved = panel.querySelector('[data-screening-saved]');
    const failed = panel.querySelector('[data-screening-failed]');
    const skipped = panel.querySelector('[data-screening-skipped]');
    let retries = 0;

    async function checkProgress() {
        try {
            const response = await fetch(panel.dataset.progressUrl, {
                cache: 'no-store',
                headers: { Accept: 'application/json' }
            });
            if (response.redirected || response.status === 401) {
                message.textContent = 'Sign in again to see Intelligent Screening progress.';
                return;
            }
            if (response.status === 404) {
                message.textContent = 'This screening run is no longer available. Reload to see saved reviews.';
                return;
            }
            if (!response.ok) throw new Error('Progress unavailable');

            const progress = await response.json();
            retries = 0;
            bar.max = progress.total;
            bar.value = progress.processed;
            message.textContent = progress.message;
            count.textContent = `${progress.processed} of ${progress.total} checked`;
            saved.textContent = progress.saved;
            failed.textContent = progress.failed;
            skipped.textContent = progress.skipped;

            if (progress.finished) {
                // Always leave the review context intact, including search, filters and scroll.
                panel.dataset.phase = progress.phase;
                const refresh = panel.querySelector('[data-review-refresh]');
                refresh.hidden = false;
                message.textContent += ' Load latest reviews when ready. This replaces the current page.';
                return;
            }
        } catch {
            retries++;
            message.textContent = retries < 4
                ? 'Reconnecting to Intelligent Screening…'
                : 'Progress is unavailable. Reload this page to check the latest status.';
            if (retries >= 4) return;
        }

        window.setTimeout(checkProgress, retries > 0 ? 3000 : 1200);
    }

    checkProgress();
}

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
