from playwright.sync_api import sync_playwright
from pathlib import Path
root=Path(__file__).resolve().parents[1]
def row(i,name,status):
    report = "screened" if i == 1 else "pending"
    report_html = '<button type="button" data-view-summary>View screening summary</button><template data-summary-template><p>Test report: recorded qualification</p></template>' if i == 1 else "Not screened"
    opts=''.join(f'<option value="{x}" {"selected" if x==status else ""}>{x}</option>' for x in (10,11,12))
    remarks = "Recorded profile: BS Computer Science; 2.00 years total recorded employment." if report == "screened" else "Pending"
    return f'<tr data-report="{report}" data-hr="unreviewed" data-elig="{status}" data-application="{i}" data-candidate-search="{name}"><td data-label="Application ID">{i}</td><th scope="row" data-label="Candidate name">{name}</th><td class="screen-profile-cell" data-label="Profile">View</td><td class="screen-evidence" data-label="Ollama Status (report)">{report_html}</td><td class="screening-remarks-cell" data-label="Ollama Remarks" data-screening-remarks><p class="screen-short-remarks">{remarks}</p></td><td class="screen-hr-decision-cell" data-label="HR Decision"><span class="badge" data-saved-eligibility>Pending</span><span data-criteria-status data-state="unreviewed"><span data-criteria-label>Pending</span></span><form class="hr-decision" id="hr-form-{i}"><input type="hidden" name="__RequestVerificationToken" value="test"><input type="hidden" name="applicationId" value="{i}"><input type="hidden" name="advertisementId" value="1"><input type="hidden" name="expectedCriteriaReview" value=""><input type="hidden" name="criteriaHash" value="abc"><select name="criteriaAssessment"><option value="unreviewed">Unreviewed</option><option value="meets">Meets</option><option value="does_not_meet">Does not meet</option><option value="review">Review</option></select><select name="eligibility">{opts}</select></form></td><td class="screen-hr-remarks-cell" data-label="HR Remarks"><textarea name="comments" form="hr-form-{i}"></textarea><button form="hr-form-{i}" type="submit">Save row</button></td></tr>'
def page(rows):
    return '''<div class="container collapsed"><aside class="sidebar hide" id="sidebar"><button id="closeBtn">Close</button></aside><button id="sidebarScrim"></button><main class="main-content"><button id="menuBtn">Menu</button></main></div><section data-shortlist data-save-url="/save"><form id="shortlistFilters" action="/filter" method="post"><input name="advertisementId" value="1"><select name="Match"><option value="all">All</option></select><div data-filter-rows></div><select name="SortField"><option value="applicationId">ID</option><option value="experienceYears">Experience</option></select><select name="SortDirection"><option value="asc">Ascending</option><option value="desc">Descending</option></select><select name="SortValue"><option value="lowest">Lowest</option><option value="highest">Highest</option></select><button type="submit">Apply</button></form><a data-clear-screen-filters href="/">Clear</a><select id="callingInterview"><option>All</option></select><input type="checkbox" name="eligibleOnly" checked><p data-export-count></p><p class="screen-result-count"><strong data-visible-count></strong></p><p data-unsaved-summary></p><button data-save-all>Save all</button><button data-discard-edits>Discard</button><p data-save-message hidden></p><input data-shortlist-search><button data-filter="all">All</button><button data-filter="12">Pending</button><select data-report-filter><option value="all">All</option><option value="screened">Screened</option><option value="pending">Pending</option></select><select data-hr-filter><option value="all">All</option><option value="meets">Meets</option></select><dialog data-summary-dialog><div data-summary-content></div><button data-close-summary>Close</button></dialog><button data-bulk="10">Eligible</button><button data-bulk="11">Ineligible</button><button data-bulk="12">Pending</button><div class="table-scroll screen-table"><table class="screening-candidate-table"><thead><tr><th>ID</th><th>Candidate name</th><th>Profile</th><th>Ollama Status</th><th>Ollama Remarks</th><th>HR Decision</th><th>HR Remarks</th></tr></thead><tbody>'''+rows+'''<tr data-shortlist-empty hidden><td>Empty</td></tr></tbody></table></div></section>'''
with sync_playwright() as p:
    browser=p.chromium.launch(executable_path=__import__('os').environ.get('CHROMIUM_PATH') or None,headless=True,args=['--no-sandbox'])
    tab=browser.new_page(); errors=[]; requests=[]; fail=[False]
    tab.on('pageerror',lambda e: errors.append(str(e)))
    native_dialogs=[]
    tab.on('dialog',lambda d:(native_dialogs.append(d.type),d.dismiss()))
    tab.set_content(page(row(1,'Alice',12)+row(2,'Bob',12)))
    tab.evaluate("""html => {window.testRequests=[]; window.failSave=false; window.fetch=async (url,opts)=>{if(String(url).includes('save')){const data=JSON.parse(opts.body);window.testRequests.push(data);return new Response(JSON.stringify(window.failSave?{message:'Conflict'}:{saved:data.edits.length}),{status:window.failSave?409:200});}window.lastFilters=Object.fromEntries(opts.body.entries());return new Response(html,{status:200});};}""",page(row(1,'Alice',10)+row(2,'Bob',12)))
    tab.add_script_tag(path=str(root/'wwwroot/js/site.js'))
    assert tab.locator('#menuBtn').get_attribute('aria-expanded')=='false'
    tab.locator('#menuBtn').click();assert tab.locator('#menuBtn').get_attribute('aria-expanded')=='true'
    tab.locator('[data-shortlist-search]').fill('Alice');assert tab.locator('tr[data-application="2"]').is_hidden()
    tab.locator('[data-bulk="10"]').click();assert tab.locator('#actionConfirmDialog').is_visible();tab.locator('#actionConfirmDialog button[value=cancel]').click();assert tab.locator('tr[data-application="1"] select[name=eligibility]').input_value()=='12';tab.locator('[data-bulk="10"]').click();tab.locator('[data-action-accept]').click();tab.wait_for_function("document.querySelector('tr[data-application=\"1\"] select[name=eligibility]').value==='10'");assert tab.locator('tr[data-application="1"] select[name=eligibility]').input_value()=='10';assert tab.locator('tr[data-application="2"] select[name=eligibility]').input_value()=='12'
    tab.locator('[data-shortlist-search]').fill('Bob');tab.locator('tr[data-application="2"] textarea[name=comments]').fill('Check');tab.locator('[data-save-all]').click();tab.wait_for_function("document.querySelector('[data-save-message]').textContent.includes('2 decision(s) saved')")
    assert len(tab.evaluate('window.testRequests.at(-1).edits'))==2;assert tab.locator('tr[data-application="1"]').get_attribute('data-elig')=='10';assert tab.locator('[data-shortlist-search]').input_value()=='Bob'
    tab.evaluate('window.failSave=true');tab.locator('tr[data-application="2"] select[name=eligibility]').select_option('11');tab.locator('[data-save-all]').click();tab.wait_for_function("document.querySelector('[data-save-message]').textContent==='Conflict'");assert tab.locator('tr[data-application="2"] select[name=eligibility]').input_value()=='11';assert tab.locator('[data-save-all]').is_enabled()
    tab.locator('[data-discard-edits]').click();assert tab.locator('#actionConfirmDialog').is_visible();tab.keyboard.press('Escape');assert tab.locator('tr[data-application="2"] select[name=eligibility]').input_value()=='11';tab.locator('[data-discard-edits]').click();tab.locator('[data-action-accept]').click();tab.wait_for_function("document.querySelector('tr[data-application=\"2\"] select[name=eligibility]').value==='12'");assert tab.locator('tr[data-application="2"] select[name=eligibility]').input_value()=='12';tab.locator('[data-clear-screen-filters]').click();tab.wait_for_function("document.querySelector('[data-save-message]').textContent==='Candidate list updated.'");assert tab.locator('[data-shortlist-search]').input_value()=='';assert tab.locator('tr[data-application="1"]').is_visible();assert not errors,errors
    tab.locator('[data-report-filter]').select_option('screened');assert tab.locator('tr[data-application="2"]').is_hidden()
    tab.locator('[data-view-summary]').click();assert tab.locator('[data-summary-dialog]').is_visible();assert 'recorded qualification' in tab.locator('[data-summary-content]').inner_text();tab.locator('[data-close-summary]').click();assert tab.locator('[data-summary-dialog]').is_hidden()
    tab.locator('[data-bulk="10"]').click();assert 'Review and save' in tab.locator('[data-save-message]').inner_text()
    tab.evaluate('window.failSave=false');tab.locator('tr[data-application="1"] select[name=criteriaAssessment]').select_option('meets');tab.locator('[data-save-all]').click();tab.wait_for_function("document.querySelector('[data-save-message]').textContent.includes('1 decision(s) saved')")
    assert tab.locator('tr[data-application="1"] [data-criteria-label]').inner_text()=='Met';assert tab.locator('tr[data-application="1"] [data-criteria-status]').get_attribute('data-state')=='meets';assert tab.evaluate('window.testRequests.at(-1).edits[0].criteriaAssessment')=='meets';assert tab.locator('tr[data-application="1"]').get_attribute('data-hr')=='meets'
    tab.locator('[data-report-filter]').select_option('all');tab.locator('[data-hr-filter]').select_option('meets');assert tab.locator('tr[data-application="1"]').is_visible();assert tab.locator('tr[data-application="2"]').is_hidden();assert not errors,errors
    tab.locator('[data-hr-filter]').select_option('all');tab.locator('[name=SortField]').select_option('experienceYears');tab.locator('[name=SortDirection]').select_option('desc');tab.locator('[name=SortValue]').select_option('highest');tab.locator('#shortlistFilters button[type=submit]').click();tab.wait_for_function("window.lastFilters?.SortField==='experienceYears'")
    assert tab.evaluate('window.lastFilters.SortDirection')=='desc';assert tab.evaluate('window.lastFilters.SortValue')=='highest'
    tab.wait_for_function("document.querySelector('[data-save-message]').textContent==='Candidate list updated.'")
    tab.locator('[data-clear-screen-filters]').click();tab.wait_for_function("!window.lastFilters?.SortField");tab.wait_for_function("document.querySelector('[name=SortField]').value==='applicationId'")
    print('PASS: sort field/direction/aggregation AJAX submission and reset.')
    print('PASS: report filter, summary modal, HR review prerequisite, saved assessment and HR filter.')
    print('PASS: default sidebar, toggle, search, visible-only bulk, hidden drafts, batch payload, saved badge, conflict retention, discard, AJAX clear filters; no JS exceptions.')
    assert not native_dialogs,native_dialogs
    print('PASS: custom confirmation cancel, Escape, confirm, discard; no native JS dialogs.')
    # Simulate a report completed by the background worker; preserve the HR form/draft.
    live=browser.new_page(); live_errors=[]; live.on('pageerror',lambda e:live_errors.append(str(e)))
    progress_html='<section data-screening-progress data-phase="running" data-progress-url="/progress" data-pause-url="/pause"><p data-screening-message></p><progress max="2" value="0"></progress><p data-screening-count></p><span data-screening-saved></span><span data-screening-failed></span><span data-screening-skipped></span><button data-pause-screening>Pause</button><a data-review-refresh href="/reviews" hidden>Load reviews</a></section>'
    original=row(1,'Alice',12).replace('data-report="screened"','data-report="pending"').replace('Recorded profile: BS Computer Science; 2.00 years total recorded employment.','Pending').replace('<button type="button" data-view-summary>View screening summary</button><template data-summary-template><p>Test report: recorded qualification</p></template>','Pending')
    live.set_content('<base href="http://localhost/">'+page(original+row(2,'Bob',12))+progress_html)
    live.evaluate("""html => {window.savedCount=0;window.fetch=async url=>new URL(url,document.baseURI).pathname==='/reviews'?new Response(html):new Response(JSON.stringify({phase:'running',total:2,processed:window.savedCount,saved:window.savedCount,failed:0,skipped:0,message:'Running',finished:false}));}""", page(row(1,'Alice',12)+row(2,'Bob',12)))
    live.add_script_tag(path=str(root/'wwwroot/js/site.js'))
    live.locator('tr[data-application="1"] textarea[name=comments]').fill('Preserve my draft')
    live.evaluate('window.savedCount=1')
    live.wait_for_function("document.querySelector('tr[data-application=\"1\"]').dataset.report==='screened'")
    assert '2.00 years' in live.locator('tr[data-application="1"] [data-screening-remarks]').inner_text()
    assert live.locator('tr[data-application="1"] textarea[name=comments]').input_value()=='Preserve my draft'
    assert live.locator('[data-save-all]').is_enabled()
    assert not live_errors,live_errors
    print('PASS: live screening status, remarks and summary refresh while preserving unsaved HR edits.')
    # Responsive CSS, including the separate HR remarks cell and form-associated save button.
    responsive=browser.new_page(viewport={"width":390,"height":844})
    responsive.set_content(page(row(1,'Alice',12)+row(2,'Bob',12)))
    responsive.add_style_tag(path=str(root/'wwwroot/css/site.css'))
    responsive.locator('[data-shortlist]').evaluate("el => el.style.padding='12px'")
    responsive.evaluate("document.body.style.margin='0'")
    assert responsive.locator('tr[data-application="1"]').evaluate("el => getComputedStyle(el).display")=='grid'
    assert responsive.locator('.screening-candidate-table').evaluate("el => el.scrollWidth <= el.clientWidth+1")
    assert responsive.locator('tr[data-application="1"] textarea').evaluate("el => el.form.id")=='hr-form-1'
    responsive.evaluate("() => {window.testRequests=[]; window.fetch=async (url,opts)=>{const data=JSON.parse(opts.body);window.testRequests.push(data);return new Response(JSON.stringify({saved:data.edits.length}),{status:200});};}")
    responsive.add_script_tag(path=str(root/'wwwroot/js/site.js'))
    responsive.locator('tr[data-application="1"] textarea').fill('Mobile row save')
    assert responsive.locator('[data-save-all]').is_enabled()
    responsive.locator('tr[data-application="1"] button[form="hr-form-1"]').click()
    responsive.wait_for_function("window.testRequests.length===1 && document.querySelector('[data-save-message]').textContent.includes('1 decision(s) saved')")
    assert responsive.evaluate("window.testRequests[0].edits[0].comments")=='Mobile row save'
    responsive.set_viewport_size({"width":1280,"height":800})
    assert responsive.locator('tr[data-application="1"]').evaluate("el => getComputedStyle(el).display")=='table-row'
    print('PASS: four separate fields, mobile card layout, desktop table layout, external remarks form association.')
    browser.close()
