"""Browser test of actual JS using simulated server progress and pause endpoints."""
from pathlib import Path
import os
from playwright.sync_api import sync_playwright
root = Path(__file__).resolve().parents[1]
html = '''<section class="screening-criteria"><form data-run-screening><input name="__RequestVerificationToken" value="test"><button type="submit">Run</button></form></section>
<section data-screening-progress data-phase="running" data-progress-url="/progress" data-pause-url="/pause?id=test">
<p data-screening-message></p><progress max="3" value="1"></progress><p data-screening-count></p>
<span data-screening-saved></span><span data-screening-failed></span><span data-screening-skipped></span>
<button data-pause-screening>Pause screening</button><a data-review-refresh href="/reviews" hidden>Load reviews</a></section>'''
with sync_playwright() as pw:
    browser = pw.chromium.launch(executable_path=os.environ.get('CHROMIUM_PATH') or None,headless=True,args=['--no-sandbox'])
    page = browser.new_page(); errors=[]
    page.on('pageerror',lambda e:errors.append(str(e)))
    page.set_content('<base href="http://localhost/">'+html)
    page.evaluate('''() => {window.phase='running'; window.posts=[]; window.reviewLoads=0;
      const state=()=>({phase:window.phase,total:3,processed:1,saved:1,failed:0,skipped:0,message:window.phase,finished:window.phase==='complete'});
      window.fetch=async (url,opts)=>{let path=new URL(url,document.baseURI);if(path.pathname==='/pause'){window.posts.push({paused:path.searchParams.get('paused'),token:opts.headers.RequestVerificationToken});window.phase=path.searchParams.get('paused')==='true'?'pausing':'running';return new Response(JSON.stringify(state()));}if(path.pathname==='/reviews'){window.reviewLoads++;return new Response('<div data-shortlist></div>');}return new Response(JSON.stringify(state()));};}''')
    page.add_script_tag(path=str(root/'wwwroot/js/site.js'))
    page.locator('[data-pause-screening]').click();page.wait_for_function("document.querySelector('[data-screening-progress]').dataset.phase==='pausing'")
    assert page.locator('[data-pause-screening]').inner_text()=='Resume screening';assert page.locator('[data-run-screening] button').is_disabled()
    page.evaluate("window.phase='paused'");page.wait_for_function("document.querySelector('[data-screening-progress]').dataset.phase==='paused' && window.reviewLoads>0")
    assert page.locator('[data-review-refresh]').is_visible()
    page.locator('[data-pause-screening]').click();page.wait_for_function("document.querySelector('[data-screening-progress]').dataset.phase==='running'")
    assert page.locator('[data-pause-screening]').inner_text()=='Pause screening';assert page.evaluate('window.posts')==[{'paused':'true','token':'test'},{'paused':'false','token':'test'}]
    page.evaluate("window.phase='complete'");page.wait_for_function("document.querySelector('[data-screening-progress]').dataset.phase==='complete'")
    assert page.locator('[data-pause-screening]').is_hidden();assert page.locator('[data-run-screening] button').is_enabled();assert not errors,errors
    print('PASS: pause request, pausing state, paused report refresh, resume, antiforgery token and completed state.')
    browser.close()
