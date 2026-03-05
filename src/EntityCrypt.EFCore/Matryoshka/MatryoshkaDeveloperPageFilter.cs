using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace EntityCrypt.EFCore.Matryoshka;

/// <summary>
/// فلتر يستبدل صفحة خطأ EF Core بالكامل بمعالج هجرات Matryoshka المؤسسي.
/// يُسجّل كـ <see cref="IDeveloperPageExceptionFilter"/>.
/// </summary>
internal sealed partial class MatryoshkaDeveloperPageFilter : IDeveloperPageExceptionFilter
{
    public async Task HandleExceptionAsync(ErrorContext errorContext, Func<ErrorContext, Task> next)
    {
        var response = errorContext.HttpContext.Response;
        var originalBody = response.Body;

        // التقاط HTML من الفلتر التالي (DatabaseDeveloperPageExceptionFilter)
        using var buffer = new MemoryStream();
        response.Body = buffer;
        await next(errorContext);
        buffer.Position = 0;
        var originalHtml = Encoding.UTF8.GetString(buffer.ToArray());

        // هل هذا خطأ Matryoshka؟
        if (!originalHtml.Contains("matryoshka_", StringComparison.OrdinalIgnoreCase))
        {
            // ليس خطأ Matryoshka — أعد HTML الأصلي كما هو
            response.Body = originalBody;
            response.ContentLength = buffer.Length;
            buffer.Position = 0;
            await buffer.CopyToAsync(originalBody);
            return;
        }

        // استخراج معلومات من الصفحة الأصلية
        var targetDb = ExtractDbName(originalHtml);
        var pendingMigrations = ExtractPendingMigrations(originalHtml);
        var contextName = ExtractContextName(originalHtml);

        // استبدال الصفحة بالكامل بمعالج Matryoshka المؤسسي
        var wizardHtml = GenerateWizardPage(targetDb, pendingMigrations, contextName);
        var bytes = Encoding.UTF8.GetBytes(wizardHtml);
        response.Body = originalBody;
        response.ContentLength = bytes.Length;
        response.ContentType = "text/html; charset=utf-8";
        await response.Body.WriteAsync(bytes);
    }

    private static string ExtractDbName(string html)
    {
        var m = MatryoshkaDbNameRegex().Match(html);
        return m.Success ? m.Groups[1].Value : "matryoshka_unknown";
    }

    private static List<string> ExtractPendingMigrations(string html)
    {
        var list = new List<string>();
        foreach (Match m in MigrationItemRegex().Matches(html))
            list.Add(m.Groups[1].Value.Trim());
        return list;
    }

    private static string ExtractContextName(string html)
    {
        // EF Core page shows context name as plain text before the migration list
        var m = ContextNameRegex().Match(html);
        return m.Success ? m.Groups[1].Value.Trim() : "DbContext";
    }

    [GeneratedRegex(@"matryoshka_([a-f0-9]{8})", RegexOptions.IgnoreCase)]
    private static partial Regex MatryoshkaDbNameRegex();

    [GeneratedRegex(@"<li>\s*([^<]+)</li>", RegexOptions.IgnoreCase)]
    private static partial Regex MigrationItemRegex();

    [GeneratedRegex(@"database\(s\):\s*</p>\s*<p[^>]*>\s*(\w+)", RegexOptions.IgnoreCase)]
    private static partial Regex ContextNameRegex();

    private static string GenerateWizardPage(string targetDb, List<string> migrations, string contextName)
    {
        var migrationsJson = string.Join(",", migrations.Select(m => $"\"{Esc(m)}\""));
        var html = WizardTemplate
            .Replace("{{TARGET_DB}}", Esc(targetDb))
            .Replace("{{CONTEXT_NAME}}", Esc(contextName))
            .Replace("{{MIGRATIONS_JSON}}", migrationsJson)
            .Replace("{{MIGRATION_COUNT}}", migrations.Count.ToString());
        return html;
    }

    private static string Esc(string s) => System.Net.WebUtility.HtmlEncode(s);

    #region Enterprise Wizard HTML

    private const string WizardTemplate = """
<!DOCTYPE html>
<html lang="en" dir="ltr">
<head>
<meta charset="utf-8"/>
<meta name="viewport" content="width=device-width,initial-scale=1"/>
<title>Matryoshka — Database Migration Wizard</title>
<style>
:root{--bg:#1b1b2f;--surface:#162447;--surface2:#1f4068;--border:#0f3460;
--accent:#e94560;--accent-hover:#c73e55;--info:#00d2ff;--success:#00c853;
--warn:#ffd600;--text:#e0e0e0;--muted:#888;--font:'Segoe UI',system-ui,sans-serif;--mono:'Cascadia Code','Consolas',monospace;}
*{box-sizing:border-box;margin:0;padding:0;}
body{font-family:var(--font);background:var(--bg);color:var(--text);min-height:100vh;}
.wizard{max-width:900px;margin:0 auto;padding:24px;}
.header{display:flex;align-items:center;gap:16px;padding:20px 24px;
background:var(--surface);border:1px solid var(--border);border-radius:8px 8px 0 0;
border-bottom:2px solid var(--accent);}
.header-icon{font-size:2.2em;}
.header h1{font-size:1.3em;color:var(--accent);font-weight:600;}
.header .sub{color:var(--muted);font-size:.85em;margin-top:2px;}
/* Steps bar */
.steps-bar{display:flex;background:var(--surface);border:1px solid var(--border);border-top:0;padding:12px 24px;gap:4px;}
.step-pill{flex:1;text-align:center;padding:8px 4px;border-radius:4px;font-size:.8em;
font-weight:600;color:var(--muted);background:var(--bg);border:1px solid var(--border);transition:all .3s;}
.step-pill.active{background:var(--accent);color:#fff;border-color:var(--accent);}
.step-pill.done{background:var(--success);color:#fff;border-color:var(--success);}
/* Content */
.content{background:var(--surface);border:1px solid var(--border);border-top:0;
padding:28px 24px;border-radius:0 0 8px 8px;min-height:320px;}
.panel{display:none;} .panel.active{display:block;}
/* Cards */
.info-card{background:var(--bg);border:1px solid var(--border);border-radius:6px;padding:14px 16px;margin:12px 0;}
.info-card .label{color:var(--muted);font-size:.75em;text-transform:uppercase;letter-spacing:1px;margin-bottom:4px;}
.info-card .value{font-family:var(--mono);color:var(--info);font-size:.95em;}
.info-row{display:grid;grid-template-columns:1fr 1fr;gap:12px;}
/* Tables */
table{width:100%;border-collapse:collapse;margin:12px 0;font-size:.85em;}
th{background:var(--surface2);color:var(--info);text-align:left;padding:8px 12px;
border:1px solid var(--border);font-weight:600;}
td{padding:8px 12px;border:1px solid var(--border);font-family:var(--mono);font-size:.85em;}
tr:nth-child(even){background:rgba(0,0,0,.15);}
/* Alert boxes */
.alert{padding:12px 16px;border-radius:6px;margin:12px 0;display:flex;align-items:flex-start;gap:10px;font-size:.9em;}
.alert-info{background:rgba(0,210,255,.08);border:1px solid rgba(0,210,255,.3);}
.alert-warn{background:rgba(255,214,0,.08);border:1px solid rgba(255,214,0,.3);}
.alert-success{background:rgba(0,200,83,.08);border:1px solid rgba(0,200,83,.3);}
.alert-error{background:rgba(233,69,96,.08);border:1px solid rgba(233,69,96,.3);}
/* Buttons */
.btn{padding:10px 22px;border:none;border-radius:6px;font-weight:600;font-size:.9em;
cursor:pointer;transition:all .2s;display:inline-flex;align-items:center;gap:6px;}
.btn:disabled{opacity:.5;cursor:not-allowed;}
.btn-primary{background:var(--accent);color:#fff;} .btn-primary:hover:not(:disabled){background:var(--accent-hover);}
.btn-success{background:var(--success);color:#fff;} .btn-success:hover:not(:disabled){background:#00a844;}
.btn-outline{background:transparent;color:var(--info);border:1px solid var(--border);}
.btn-outline:hover:not(:disabled){background:var(--surface2);}
.actions{display:flex;justify-content:space-between;margin-top:20px;padding-top:16px;border-top:1px solid var(--border);}
/* Input */
.input-group{margin:12px 0;}
.input-group label{display:block;color:var(--muted);font-size:.8em;margin-bottom:4px;text-transform:uppercase;letter-spacing:.5px;}
.input-group input{width:100%;padding:10px 14px;background:var(--bg);border:2px solid var(--border);
border-radius:6px;color:var(--info);font-family:var(--mono);font-size:.95em;}
.input-group input:focus{outline:0;border-color:var(--info);}
/* Log */
.log{background:#0d0d1a;border:1px solid var(--border);border-radius:6px;padding:12px;
max-height:200px;overflow-y:auto;font-family:var(--mono);font-size:.8em;line-height:1.6;}
.log .ts{color:var(--muted);} .log .ok{color:var(--success);} .log .err{color:var(--accent);} .log .inf{color:var(--info);}
/* Spinner */
.spinner{display:inline-block;width:16px;height:16px;border:2px solid rgba(255,255,255,.3);
border-top-color:#fff;border-radius:50%;animation:spin .6s linear infinite;}
@keyframes spin{to{transform:rotate(360deg)}}
/* Code block */
.code{background:var(--bg);border:1px solid var(--border);border-radius:4px;padding:10px 14px;
font-family:var(--mono);font-size:.85em;color:var(--info);overflow-x:auto;margin:8px 0;}
</style>
</head>
<body>
<div class="wizard">

<!-- Header -->
<div class="header">
<span class="header-icon">🔐</span>
<div>
<h1>Matryoshka — Database Migration Wizard</h1>
<div class="sub">Encrypted database management &bull; <span id="hdrDb">{{TARGET_DB}}</span></div>
</div>
</div>

<!-- Steps Bar -->
<div class="steps-bar">
<div class="step-pill active" id="sp1">1 &mdash; Detect</div>
<div class="step-pill" id="sp2">2 &mdash; Review</div>
<div class="step-pill" id="sp3">3 &mdash; Backup</div>
<div class="step-pill" id="sp4">4 &mdash; Execute</div>
<div class="step-pill" id="sp5">5 &mdash; Verify</div>
</div>

<div class="content">

<!-- ===== Step 1: Detect ===== -->
<div class="panel active" id="p1">
<h2 style="margin-bottom:12px">Step 1 — Detect Environment</h2>
<p style="color:var(--muted);margin-bottom:16px">Scanning server for existing Matryoshka databases&hellip;</p>
<div id="scanResult"></div>
<div id="scanStatus" class="alert alert-info"><span class="spinner"></span> Scanning databases on server&hellip;</div>

<!-- Old key input — hidden until needed -->
<div id="oldKeySection" style="display:none">
<div class="input-group">
<label for="oldKeyInput">Previous Master Key</label>
<input type="password" id="oldKeyInput" placeholder="Enter the old encryption key to migrate data&hellip;" autocomplete="off"/>
</div>
<button class="btn btn-primary" id="btnValidateKey" onclick="validateOldKey()">Validate Key</button>
<div id="keyValidation"></div>
</div>

<div class="actions">
<div></div>
<button class="btn btn-primary" id="btnNext1" disabled onclick="goStep(2)">Next &rarr;</button>
</div>
</div>

<!-- ===== Step 2: Review ===== -->
<div class="panel" id="p2">
<h2 style="margin-bottom:12px">Step 2 — Review Changes</h2>
<div id="reviewContent"></div>
<div class="actions">
<button class="btn btn-outline" onclick="goStep(1)">&larr; Back</button>
<button class="btn btn-primary" id="btnNext2" onclick="goStep(3)">Next &rarr;</button>
</div>
</div>

<!-- ===== Step 3: Backup ===== -->
<div class="panel" id="p3">
<h2 style="margin-bottom:12px">Step 3 — Backup (Recommended)</h2>
<div id="backupContent"></div>
<div class="actions">
<button class="btn btn-outline" onclick="goStep(2)">&larr; Back</button>
<button class="btn btn-primary" id="btnNext3" onclick="goStep(4)">Skip Backup &amp; Continue &rarr;</button>
</div>
</div>

<!-- ===== Step 4: Execute ===== -->
<div class="panel" id="p4">
<h2 style="margin-bottom:12px">Step 4 — Execute Migration</h2>
<div id="execContent"></div>
<div class="log" id="execLog"></div>
<div class="actions">
<button class="btn btn-outline" id="btnBack4" onclick="goStep(3)">&larr; Back</button>
<button class="btn btn-success" id="btnExec" onclick="executeMigration()">&#9654; Apply Migrations</button>
</div>
</div>

<!-- ===== Step 5: Verify ===== -->
<div class="panel" id="p5">
<h2 style="margin-bottom:12px">Step 5 — Verification</h2>
<div id="verifyContent"></div>
<div class="actions">
<div></div>
<button class="btn btn-success" onclick="location.reload()">&#10003; Done — Reload Application</button>
</div>
</div>

</div><!-- .content -->
</div><!-- .wizard -->

<script>
const CFG={targetDb:'{{TARGET_DB}}',ctx:'{{CONTEXT_NAME}}',migrations:[{{MIGRATIONS_JSON}}],migrationCount:{{MIGRATION_COUNT}}};
const API='/__matryoshka/api';
let STATE={scenario:'unknown',oldKey:null,oldDb:null,existingDbs:[],provider:'SqlServer',connStr:'',tables:[]};

// Step navigation
function goStep(n){
 for(let i=1;i<=5;i++){
  document.getElementById('p'+i).classList.toggle('active',i===n);
  const sp=document.getElementById('sp'+i);
  sp.classList.toggle('active',i===n);
  sp.classList.toggle('done',i<n);
 }
 if(n===2) buildReview();
 if(n===3) buildBackup();
 if(n===4) buildExec();
}

// API helper
async function api(path,body){
 const r=await fetch(API+path,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body||{})});
 return r.json();
}

// Step 1: Scan
async function scanDatabases(){
 try{
  const d=await api('/scan',{targetDb:CFG.targetDb});
  STATE.existingDbs=d.existingDatabases||[];
  STATE.provider=d.provider||'SqlServer';
  STATE.connStr=d.serverConnectionString||'';

  let h='';
  if(d.scenario==='first_setup'){
   STATE.scenario='first_setup';
   h+=`<div class="alert alert-success">&#10003; <strong>First-Time Setup</strong> — No previous Matryoshka databases found on this server. This is a fresh encrypted database installation.</div>`;
   h+=infoRow('Target Database','matryoshka_'+CFG.targetDb,'Provider',STATE.provider);
   h+=migrationTable();
   document.getElementById('oldKeySection').style.display='none';
   document.getElementById('btnNext1').disabled=false;
  }else if(d.scenario==='key_rotation'){
   STATE.scenario='key_rotation';
   h+=`<div class="alert alert-warn">&#9888; <strong>Key Change Detected</strong> — Found ${STATE.existingDbs.length} existing Matryoshka database(s). The current key maps to a new database that does not exist yet.</div>`;
   h+=`<div class="info-card"><div class="label">Existing Databases on Server</div>`;
   STATE.existingDbs.forEach(db=>{ h+=`<div class="value">${esc(db)}</div>`; });
   h+=`</div>`;
   h+=infoRow('New Target','matryoshka_'+CFG.targetDb,'Action Required','Provide old key OR create fresh DB');
   h+=migrationTable();
   document.getElementById('oldKeySection').style.display='block';
   document.getElementById('btnNext1').disabled=false;
  }else{
   STATE.scenario='pending_migrations';
   h+=`<div class="alert alert-info">&#8505; <strong>Pending Migrations</strong> — Database exists. Apply ${CFG.migrationCount} pending migration(s).</div>`;
   h+=migrationTable();
   document.getElementById('btnNext1').disabled=false;
  }
  document.getElementById('scanResult').innerHTML=h;
  document.getElementById('scanStatus').style.display='none';
 }catch(e){
  document.getElementById('scanStatus').innerHTML=`<span style="color:var(--accent)">&#10007;</span> Scan failed: ${esc(e.message)}. Falling back to manual mode.`;
  document.getElementById('scanStatus').className='alert alert-error';
  STATE.scenario='first_setup';
  document.getElementById('btnNext1').disabled=false;
 }
}

async function validateOldKey(){
 const key=document.getElementById('oldKeyInput').value.trim();
 if(!key){document.getElementById('keyValidation').innerHTML='<div class="alert alert-warn">Please enter the old key.</div>';return;}
 document.getElementById('keyValidation').innerHTML='<div class="alert alert-info"><span class="spinner"></span> Performing cryptographic key verification&hellip;</div>';
 const btn=document.getElementById('btnValidateKey');
 btn.disabled=true;
 try{
  const d=await api('/validate-key',{oldKey:key,targetDb:CFG.targetDb});
  let h='';

  if(!d.valid){
   // ❌ فشل التحقق
   STATE.oldKey=null; STATE.oldDb=null; STATE.tables=[];
   if(d.proofStatus==='mismatch'){
    h+=`<div class="alert alert-error">&#10007; <strong>CRITICAL — Key Fingerprint Mismatch</strong><br/>`;
    h+=`The database <code>${esc(d.oldDbName)}</code> exists, but its cryptographic fingerprint does NOT match this key.<br/>`;
    h+=`<strong>This key did NOT create this database. Using it would corrupt data.</strong></div>`;
   }else if(d.proofStatus==='database_not_found'){
    h+=`<div class="alert alert-error">&#10007; <strong>Database Not Found</strong><br/>`;
    h+=`No database named <code>${esc(d.oldDbName)}</code> exists on this server. The key does not match any known database.</div>`;
   }else{
    h+=`<div class="alert alert-error">&#10007; ${esc(d.error||'Validation failed.')}</div>`;
   }
   btn.disabled=false;
   document.getElementById('keyValidation').innerHTML=h;
   return;
  }

  // ✅ أو ⚠️ — المفتاح مقبول
  STATE.oldKey=key; STATE.oldDb=d.oldDbName; STATE.tables=d.tables||[];
  STATE.proofStatus=d.proofStatus;

  if(d.proofStatus==='verified'){
   h+=`<div class="alert alert-success">&#10003; <strong>Cryptographically Verified</strong> — Key fingerprint matches database <code>${esc(d.oldDbName)}</code>.<br/>`;
   h+=`<span style="font-size:.85em;color:var(--muted)">Verification: HMAC-SHA256 constant-time comparison passed.</span></div>`;
  }else if(d.proofStatus==='no_proof_table'){
   h+=`<div class="alert alert-warn">&#9888; <strong>Legacy Database — No Cryptographic Proof</strong><br/>`;
   h+=`Database <code>${esc(d.oldDbName)}</code> was created before key proof was introduced.<br/>`;
   h+=`The key maps to the correct database name, but cannot be cryptographically verified.<br/>`;
   h+=`<strong>Proceed with extreme caution. Verify table structure matches your schema before migrating.</strong></div>`;
  }

  if(STATE.tables.length>0){
   h+=`<table><thead><tr><th>Table</th><th>Rows</th><th>Columns</th></tr></thead><tbody>`;
   STATE.tables.forEach(t=>{h+=`<tr><td>${esc(t.name)}</td><td>${t.rows}</td><td>${t.encryptedCols}</td></tr>`;});
   h+=`</tbody></table>`;
  }
  document.getElementById('keyValidation').innerHTML=h;
 }catch(e){
  document.getElementById('keyValidation').innerHTML=`<div class="alert alert-error">&#10007; ${esc(e.message)}</div>`;
  document.getElementById('btnValidateKey').disabled=false;
 }
}

// Step 2: Review
function buildReview(){
 let h='';
 // ═══ Proof Status Badge ═══
 if(STATE.scenario==='key_rotation'&&STATE.oldDb){
  const ps=STATE.proofStatus;
  if(ps==='verified'){
   h+=`<div class="alert alert-success">&#128274; <strong>Key Proof: VERIFIED</strong> — HMAC-SHA256 fingerprint match confirmed for <code>${esc(STATE.oldDb)}</code>.</div>`;
  }else if(ps==='no_proof_table'){
   h+=`<div class="alert alert-warn">&#9888; <strong>Key Proof: LEGACY</strong> — No cryptographic proof in <code>${esc(STATE.oldDb)}</code>. Name-derivation match only.<br/>`;
   h+=`<button class="btn btn-outline" style="margin-top:8px" onclick="stampLegacy()">&#128274; Stamp Proof on Legacy DB</button> <span id="stampStatus"></span></div>`;
  }
 }else if(STATE.scenario==='first_setup'){
  h+=`<div class="alert alert-success">&#10003; <strong>Fresh Installation</strong> — No previous data. Key proof will be stamped automatically.</div>`;
 }

 h+=`<div class="info-row">`;
 h+=card('Scenario',STATE.scenario==='first_setup'?'Fresh Installation':STATE.scenario==='key_rotation'?'Key Rotation':'Apply Pending Migrations');
 h+=card('Target Database','matryoshka_'+CFG.targetDb);
 h+=`</div>`;
 if(STATE.oldDb){
  h+=`<div class="info-row">${card('Source (Old) Database',STATE.oldDb)}${card('Data Migration','Yes — decrypt &rarr; re-encrypt')}</div>`;
 }
 h+=`<h3 style="margin:16px 0 8px;color:var(--info)">Migrations to Apply</h3>`;
 h+=migrationTable();
 if(STATE.tables&&STATE.tables.length>0){
  h+=`<h3 style="margin:16px 0 8px;color:var(--info)">Source Data Preview</h3>`;
  h+=`<table><thead><tr><th>Table</th><th>Rows</th><th>Columns</th></tr></thead><tbody>`;
  STATE.tables.forEach(t=>{h+=`<tr><td>${esc(t.name)}</td><td>${t.rows}</td><td>${t.encryptedCols}</td></tr>`;});
  h+=`</tbody></table>`;
 }
 h+=`<div class="alert alert-info">&#8505; All operations are atomic. On failure, no changes are committed. Old database is NEVER deleted.</div>`;
 document.getElementById('reviewContent').innerHTML=h;
}

async function stampLegacy(){
 const st=document.getElementById('stampStatus');
 st.innerHTML='<span class="spinner"></span> Stamping proof&hellip;';
 try{
  const d=await api('/stamp-legacy',{key:STATE.oldKey});
  if(d.success){
   st.innerHTML=`<span style="color:var(--success)">&#10003; Proof stamped (${esc(d.fingerprint)}). ${d.tablesFound} tables verified.</span>`;
   STATE.proofStatus='verified';
  }else{
   st.innerHTML=`<span style="color:var(--accent)">&#10007; ${esc(d.error)}</span>`;
  }
 }catch(e){
  st.innerHTML=`<span style="color:var(--accent)">&#10007; ${esc(e.message)}</span>`;
 }
}

// Step 3: Backup
function buildBackup(){
 let h='';
 const isSQL=STATE.provider.includes('Sql');
 if(STATE.scenario==='key_rotation'&&STATE.oldDb){
  h+=`<div class="alert alert-warn">&#9888; <strong>Recommended:</strong> Back up the old database before migration.</div>`;
  if(isSQL){
   h+=`<h3 style="margin:12px 0 8px;color:var(--info)">SQL Server Backup Command</h3>`;
   h+=`<div class="code">BACKUP DATABASE [${esc(STATE.oldDb)}]<br/>TO DISK = N'C:\\Backups\\${esc(STATE.oldDb)}_backup.bak'<br/>WITH FORMAT, INIT, NAME = N'${esc(STATE.oldDb)}-Full';</div>`;
   h+=`<h3 style="margin:12px 0 8px;color:var(--info)">Via sqlcmd</h3>`;
   h+=`<div class="code">sqlcmd -S (localdb)\\mssqllocaldb -Q "BACKUP DATABASE [${esc(STATE.oldDb)}] TO DISK='${esc(STATE.oldDb)}.bak' WITH FORMAT"</div>`;
  }else{
   h+=`<div class="code">-- Provider: ${esc(STATE.provider)}<br/>-- Use your provider's backup tool before proceeding.</div>`;
  }
  h+=`<div style="margin-top:12px"><button class="btn btn-success" onclick="runBackup()">&#128190; Create Backup Now</button> <span id="backupStatus"></span></div>`;
  document.getElementById('btnNext3').textContent='Continue →';
 }else{
  h+=`<div class="alert alert-info">&#8505; This is a fresh installation. No existing data to back up.</div>`;
  document.getElementById('btnNext3').textContent='Continue →';
 }
 document.getElementById('backupContent').innerHTML=h;
}

async function runBackup(){
 document.getElementById('backupStatus').innerHTML='<span class="spinner"></span> Creating backup&hellip;';
 try{
  const d=await api('/backup',{dbName:STATE.oldDb});
  document.getElementById('backupStatus').innerHTML=d.success
   ?`<span style="color:var(--success)">&#10003; Backup saved: ${esc(d.path||'completed')}</span>`
   :`<span style="color:var(--accent)">&#10007; ${esc(d.error)}</span>`;
 }catch(e){
  document.getElementById('backupStatus').innerHTML=`<span style="color:var(--accent)">&#10007; ${esc(e.message)}</span>`;
 }
}

// Step 4: Execute
function buildExec(){
 let h='';
 h+=`<div class="alert alert-info">&#9654; Review the actions below, then type <strong>CONFIRM</strong> and click <strong>Apply Migrations</strong>.</div>`;

 // ═══ Summary of what will happen ═══
 h+=`<div class="info-card"><div class="label">Actions to Execute</div><div class="value" style="line-height:1.8">`;
 h+=`1. Create database <code>matryoshka_${esc(CFG.targetDb)}</code><br/>`;
 h+=`2. Apply ${CFG.migrationCount} pending migration(s)<br/>`;
 h+=`3. Stamp cryptographic key proof (HMAC-SHA256)<br/>`;
 if(STATE.oldKey){
  h+=`4. Copy data from <code>${esc(STATE.oldDb)}</code> → <code>matryoshka_${esc(CFG.targetDb)}</code><br/>`;
  h+=`5. Old database remains UNTOUCHED<br/>`;
 }
 h+=`</div></div>`;

 if(STATE.oldKey && STATE.proofStatus==='no_proof_table'){
  h+=`<div class="alert alert-warn">&#9888; Source database has no cryptographic proof. Data will be copied based on name-derivation match. Verify carefully after migration.</div>`;
 }

 // ═══ CONFIRM input ═══
 h+=`<div class="input-group" style="margin-top:16px">`;
 h+=`<label for="confirmInput">Type CONFIRM to proceed</label>`;
 h+=`<input type="text" id="confirmInput" placeholder="CONFIRM" autocomplete="off" oninput="checkConfirm()"/>`;
 h+=`</div>`;

 document.getElementById('execContent').innerHTML=h;
 document.getElementById('execLog').innerHTML='';
 document.getElementById('btnExec').disabled=true;
 document.getElementById('btnExec').innerHTML='&#9654; Apply Migrations';
}

function checkConfirm(){
 const v=document.getElementById('confirmInput').value.trim();
 document.getElementById('btnExec').disabled=(v!=='CONFIRM');
}

async function executeMigration(){
 const btn=document.getElementById('btnExec');
 btn.disabled=true; btn.innerHTML='<span class="spinner"></span> Executing&hellip;';
 document.getElementById('btnBack4').disabled=true;
 const log=document.getElementById('execLog');
 function addLog(cls,msg){log.innerHTML+=`<div><span class="ts">${new Date().toLocaleTimeString()}</span> <span class="${cls}">${msg}</span></div>`;log.scrollTop=log.scrollHeight;}

 addLog('inf','Starting migration process&hellip;');
 try{
  addLog('inf','Applying EF Core migrations to matryoshka_'+CFG.targetDb+'&hellip;');
  const migrate=await api('/apply-migrations',{targetDb:CFG.targetDb});
  if(migrate.success){
   addLog('ok','&#10003; Migrations applied successfully.');
  }else{
   addLog('err','&#10007; Migration failed: '+esc(migrate.error||'Unknown error'));
   btn.disabled=false; btn.innerHTML='&#9654; Retry';
   document.getElementById('btnBack4').disabled=false;
   return;
  }

  if(STATE.oldKey){
   addLog('inf','Starting data migration from '+STATE.oldDb+'&hellip;');
   const rot=await api('/rotate-data',{oldKey:STATE.oldKey,targetDb:CFG.targetDb});
   if(rot.success){
    addLog('ok','&#10003; Data migrated: '+rot.rowCount+' rows transferred.');
   }else{
    addLog('err','&#10007; Data migration failed: '+esc(rot.error||''));
    addLog('inf','The new database schema is ready. Old data remains in '+STATE.oldDb+'.');
   }
  }

  addLog('ok','&#10003; All operations completed.');
  goStep(5);
  buildVerify(true);
 }catch(e){
  addLog('err','&#10007; Error: '+esc(e.message));
  btn.disabled=false; btn.innerHTML='&#9654; Retry';
  document.getElementById('btnBack4').disabled=false;
 }
}

function buildVerify(ok){
 let h='';
 if(ok){
  h+=`<div class="alert alert-success">&#10003; <strong>Migration Completed Successfully</strong></div>`;
  h+=`<div class="info-row">${card('Database','matryoshka_'+CFG.targetDb)}${card('Status','Ready')}</div>`;
  if(STATE.oldKey){
   h+=`<div class="alert alert-info">&#128274; Data was migrated from <code>${esc(STATE.oldDb)}</code>. The old database was not deleted.</div>`;
  }
  h+=`<h3 style="margin:16px 0 8px;color:var(--success)">Rollback Instructions</h3>`;
  h+=`<p style="color:var(--muted);font-size:.9em">To revert, change the master key back to the old value in your configuration. The old database remains intact.</p>`;
  h+=`<div class="code">// Revert to old key:<br/>options.UseMatryoshka("old-key-here");</div>`;
 }
 document.getElementById('verifyContent').innerHTML=h;
}

// Helpers
function esc(s){const d=document.createElement('div');d.textContent=s||'';return d.innerHTML;}
function card(lbl,val){return `<div class="info-card"><div class="label">${esc(lbl)}</div><div class="value">${val}</div></div>`;}
function infoRow(l1,v1,l2,v2){return `<div class="info-row">${card(l1,v1)}${card(l2,v2)}</div>`;}
function migrationTable(){
 if(CFG.migrations.length===0) return '<p style="color:var(--muted)">No pending migrations.</p>';
 let h='<table><thead><tr><th>#</th><th>Migration</th><th>Status</th></tr></thead><tbody>';
 CFG.migrations.forEach((m,i)=>{h+=`<tr><td>${i+1}</td><td>${esc(m)}</td><td style="color:var(--warn)">Pending</td></tr>`;});
 return h+'</tbody></table>';
}

// Auto-start scan on load
scanDatabases();
</script>
</body>
</html>
""";

    #endregion
}
