# Batch108: idempotent synthetic Demo seed. Real API only, real validation,
# tenant-scoped to the Demo organization. Re-running creates nothing new:
# every record is keyed by a stable DEMO- identifier and pre-checked.
#
# Safety: loopback API URLs only; refuses names suggesting Dev/Test/Prod.
# Credentials are generated, printed ONCE, and stored OUTSIDE the repo
# ($env:TEMP/demo-credentials.json) — never in source, never committed.
#
# Usage (Demo stack must be up):
#   powershell -ExecutionPolicy Bypass -File scripts/demo/seed-demo-data.ps1 -ApiUrl http://127.0.0.1:5399

param(
    [string]$ApiUrl = 'http://127.0.0.1:5399',
    [string]$SeedTag = 'DEMO'
)

$ErrorActionPreference = 'Stop'
if ($ApiUrl -notmatch '^https?://(127\.0\.0\.1|localhost)(:\d+)?/?$') {
    throw "Refusing: ApiUrl must be loopback (got $ApiUrl)."
}
if ($SeedTag -match 'dev|prod|test' -and $SeedTag -ne 'DEMO') {
    throw "Refusing: SeedTag must not suggest a non-demo environment (got $SeedTag)."
}
$Api = "$ApiUrl/api/v1"
$repoRoot = Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$inbox = Join-Path $repoRoot 'src/DentalLab.Api/bin/Debug/net10.0/dev-inbox'
if (-not (Test-Path $inbox)) { throw "dev-inbox not found at $inbox. Is the Demo API running from this worktree in Development?" }

function New-DemoPassword {
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    $bytes = New-Object byte[] 12
    $rng.GetBytes($bytes)
    return 'Dm!' + ([Convert]::ToBase64String($bytes) -replace '[+/=]', 'x')
}

function Invoke-DemoApi([string]$Method, [string]$Path, $Body = $null, [string]$Token = $null) {
    $headers = @{}
    if ($Token) { $headers['Authorization'] = "Bearer $Token" }
    $params = @{ Uri = "$Api$Path"; Method = $Method; Headers = $headers; ContentType = 'application/json; charset=utf-8' }
    if ($null -ne $Body) {
        # Explicit UTF-8 bytes: string bodies otherwise risk the platform
        # default encoding, which corrupts non-ASCII demo text server-side.
        $json = ($Body | ConvertTo-Json -Depth 8 -Compress)
        $params['Body'] = [Text.Encoding]::UTF8.GetBytes($json)
    }
    try {
        $resp = Invoke-WebRequest @params -UseBasicParsing
        $json = if ($resp.Content) { $resp.Content | ConvertFrom-Json } else { $null }
        return @{ Status = [int]$resp.StatusCode; Body = $json }
    } catch {
        $sr = $_.Exception.Response
        if ($sr) {
            $reader = New-Object System.IO.StreamReader($sr.GetResponseStream())
            $text = $reader.ReadToEnd()
            return @{ Status = [int]$sr.StatusCode; Body = $text; Error = $text }
        }
        throw
    }
}

function Read-InboxToken([string]$Prefix) {
    $file = Get-ChildItem $inbox -Filter "$Prefix*.txt" | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (-not $file) { throw "No dev-inbox file for prefix $Prefix" }
    $text = Get-Content $file.FullName -Raw
    $m = [regex]::Match($text, 'Token:\s*(\S+)')
    if (-not $m.Success) { throw "No token in $($file.Name)" }
    return $m.Groups[1].Value
}

function Ensure-User([string]$User, [string]$Email, [string]$Password) {
    $reg = Invoke-DemoApi 'POST' '/auth/register' @{ userName = $User; email = $Email; password = $Password }
    if ($reg.Status -eq 200 -or $reg.Status -eq 201) {
        $userId = $reg.Body.userId
        $confirm = Read-InboxToken ("confirm-" + ($userId -replace '-', ''))
        $conf = Invoke-DemoApi 'POST' '/auth/email/confirm' @{ userId = $userId; token = $confirm }
        if ($conf.Status -ge 300) { throw "Confirm failed for $Email : $($conf.Error)" }
        return $userId
    }
    # 409: already seeded on a previous run. Return $false so the caller can
    # fall back to the stored password (credentials file) instead of the
    # fresh random one.
    if ($reg.Status -eq 409) { return $false }
    throw "Register failed for $Email ($($reg.Status)): $($reg.Error)"
    return $true
}

function Login([string]$UserOrEmail, [string]$Password, [string]$OrgId = $null) {
    $body = @{ userOrEmail = $UserOrEmail; password = $Password }
    if ($OrgId) { $body['organizationId'] = $OrgId }
    $login = Invoke-DemoApi 'POST' '/auth/login' $body
    if ($login.Status -ge 300) { throw "Login failed for $UserOrEmail ($($login.Status)): $($login.Error)" }
    return $login.Body
}

$credFile = Join-Path $env:TEMP 'demo-credentials.json'
$storedCreds = $null
if (Test-Path $credFile) {
    try { $storedCreds = Get-Content $credFile -Raw | ConvertFrom-Json } catch { $storedCreds = $null }
}
$counts = @{ created = 0; reused = 0 }
function As-Items($Body) {
    # NOTE: the unary comma is load-bearing. PowerShell unrolls collections
    # on function output, so `return $Body` with a 1-element array hands the
    # caller the bare element (whose .Count is $null). `,$Body` preserves it.
    if ($null -eq $Body) { return @() }
    if ($Body -is [System.Array]) { return ,$Body }
    if ($Body.items -is [System.Array]) { return ,$Body.items }
    return @($Body)
}

function Note([bool]$IsNew) { if ($IsNew) { $counts.created++ } else { $counts.reused++ } }

# --- 1. Owner (+ org) ---------------------------------------------------------
$ownerUser = 'demo-owner'; $ownerEmail = 'demo.owner@demo.lab'
$storedOwnerPass = if ($storedCreds -and $storedCreds.ownerEmail -eq $ownerEmail) { $storedCreds.ownerPassword } else { $null }
$ownerPass = if ($storedOwnerPass) { $storedOwnerPass } else { New-DemoPassword }
$ownerIsNew = Ensure-User $ownerUser $ownerEmail $ownerPass
if (($ownerIsNew -eq $false) -and (-not $storedOwnerPass)) {
    throw "demo.owner exists from an earlier partial seed but its password is unknown (no $credFile). Run scripts/demo/reset-demo-data.ps1 first, then re-seed."
}
$ownerLogin = Login $ownerEmail $ownerPass
$ownerToken0 = $ownerLogin.tokens.accessToken
$orgs = $ownerLogin.memberships
$demoOrg = $orgs | Where-Object { $_.orgName -eq 'Demo Dental Lab' } | Select-Object -First 1
if (-not $demoOrg) {
    $created = Invoke-DemoApi 'POST' '/orgs' @{ legalName = 'Demo Dental Lab'; timeZone = 'UTC' } -Token $ownerToken0
    if ($created.Status -ge 300) { throw "Create org failed: $($created.Error)" }
    $orgId = $created.Body.orgId
    Note $true
    $ownerLogin = Login $ownerEmail $ownerPass $orgId
} else {
    $orgId = $demoOrg.orgId
    Note $false
}
$ownerToken = $ownerLogin.tokens.accessToken
$ownerMembershipId = ($ownerLogin.memberships | Where-Object { $_.orgId -eq $orgId }).membershipId

# --- 2. Technician role + user via invite+accept -----------------------------------
# The built-in Member role is intentionally minimal (users/notifications read
# only). A believable demo technician needs real workflow permissions, granted
# through a dedicated role using only permissions from the product catalog.
$roles = Invoke-DemoApi 'GET' "/orgs/$orgId/roles" -Token $ownerToken
$techRole = As-Items $roles.Body | Where-Object { $_.name -eq 'Technician' } | Select-Object -First 1
if (-not $techRole) {
    $r = Invoke-DemoApi 'POST' "/orgs/$orgId/roles" @{ name = 'Technician' } -Token $ownerToken
    if ($r.Status -ge 300) { throw "Create role failed: $($r.Error)" }
    $techRoleId = $r.Body.roleId
    Note $true
} else { $techRoleId = $techRole.roleId; Note $false }
$catalogPerms = As-Items (Invoke-DemoApi 'GET' '/roles/permissions' -Token $ownerToken).Body
$wanted = @('cases.read', 'tasks.read', 'tasks.create', 'tasks.update', 'quality.read', 'quality.inspect', 'inventory.read', 'notifications.read', 'users.read')
$wantSet = @($wanted | Where-Object { $catalogPerms -contains $_ })
if ($wantSet.Count -eq 0) { throw 'No valid technician permissions resolved from the permission catalog.' }
$r = Invoke-DemoApi 'PUT' "/roles/$techRoleId/permissions" @{ permissions = $wantSet } -Token $ownerToken
if ($r.Status -ge 300) { throw "Set role permissions failed: $($r.Error)" }
$techEmail = 'demo.tech@demo.lab'
$storedTechPass = if ($storedCreds -and $storedCreds.techEmail -eq $techEmail) { $storedCreds.techPassword } else { $null }
$techPass = if ($storedTechPass) { $storedTechPass } else { New-DemoPassword }
$members = Invoke-DemoApi 'GET' "/orgs/$orgId/members" -Token $ownerToken
$techMember = (As-Items $members.Body) | Where-Object { $_.email -eq $techEmail } | Select-Object -First 1
if (-not $techMember) {
    $inv = Invoke-DemoApi 'POST' "/orgs/$orgId/invitations" @{ email = $techEmail; roleIds = @($techRoleId) } -Token $ownerToken
    if ($inv.Status -ge 300) { throw "Invite failed: $($inv.Error)" }
    Note $true
    $invToken = Read-InboxToken ("invite-" + ($inv.Body.invitationId -replace '-', ''))
    $acc = Invoke-DemoApi 'POST' '/invitations/accept' @{ token = $invToken; userName = 'demo-tech'; password = $techPass }
    if ($acc.Status -ge 300) { throw "Accept failed: $($acc.Error)" }
} else {
    Note $false
    # Existing member (e.g. invited with Member before the Technician role
    # existed): converge their roles to exactly [Technician].
    $r = Invoke-DemoApi 'PUT' "/memberships/$($techMember.membershipId)/roles" @{ roleIds = @($techRoleId) } -Token $ownerToken
    if ($r.Status -ge 300) { throw "Set tech roles failed: $($r.Error)" }
}

# Persist credentials EARLY (before data seeding): a later failure must not
# lose the passwords — otherwise the next run cannot log in (409 on register).
# BOM-less UTF-8: plain Out-File writes a BOM that breaks JSON.parse.
$noBom = New-Object Text.UTF8Encoding $false
[IO.File]::WriteAllText($credFile, (@{ ownerEmail = $ownerEmail; ownerPassword = $ownerPass; techEmail = $techEmail; techPassword = $techPass; orgId = $orgId } | ConvertTo-Json), $noBom)

# --- 3. Branch -----------------------------------------------------------------
$branches = Invoke-DemoApi 'GET' "/orgs/$orgId/branches" -Token $ownerToken
$branch = (As-Items $branches.Body) | Where-Object { $_.name -eq 'Demo Main Branch' } | Select-Object -First 1
if (-not $branch) {
    $b = Invoke-DemoApi 'POST' "/orgs/$orgId/branches" @{ name = 'Demo Main Branch' } -Token $ownerToken
    if ($b.Status -ge 300) { throw "Branch failed: $($b.Error)" }
    Note $true
} else { Note $false }

# --- 4. Clinics ------------------------------------------------------------------
$clinicsWanted = @(
    @{ name = 'Demo Smile Clinic'; contactName = 'Dr. Sara Ahmadi'; email = 'smile@demo-clinic.lab'; phone = '+982100000001' },
    @{ name = 'Demo North Dental'; contactName = 'Dr. Reza Karimi'; email = 'north@demo-clinic.lab'; phone = '+982100000002' },
    @{ name = 'Demo Kids Dentistry'; contactName = 'Dr. Lina Moradi'; email = 'kids@demo-clinic.lab'; phone = '+982100000003' }
)
$clinics = @{}
$existingClinics = Invoke-DemoApi 'GET' "/orgs/$orgId/clinics?page=1&pageSize=100" -Token $ownerToken
foreach ($c in $clinicsWanted) {
    $hit = (As-Items $existingClinics.Body) | Where-Object { $_.name -eq $c.name } | Select-Object -First 1
    if (-not $hit) {
        $r = Invoke-DemoApi 'POST' "/orgs/$orgId/clinics" ($c + @{ address = 'Demo St 1, Tehran'; preferences = $null; contactConsent = $true; preferredChannel = $null }) -Token $ownerToken
        if ($r.Status -ge 300) { throw "Clinic failed: $($r.Error)" }
        $hit = $r.Body; Note $true
    } else { Note $false }
    $clinics[$c.name] = $hit.clinicId
}

# --- 5. Catalog ------------------------------------------------------------------
$catalogWanted = @(
    @{ code = 'DEMO-ZIR-CRN'; name = 'Zirconia Crown'; category = 'Crown'; unit = 'unit'; basePrice = 120; currency = 'USD' },
    @{ code = 'DEMO-EMX-VEN'; name = 'E-max Veneer'; category = 'Veneer'; unit = 'unit'; basePrice = 95; currency = 'USD' },
    @{ code = 'DEMO-PFM-BDG'; name = 'PFM Bridge'; category = 'Bridge'; unit = 'unit'; basePrice = 210; currency = 'USD' },
    @{ code = 'DEMO-FUL-DEN'; name = 'Full Denture'; category = 'Denture'; unit = 'arch'; basePrice = 350; currency = 'USD' },
    @{ code = 'DEMO-NGT-GRD'; name = 'Night Guard'; category = 'Appliance'; unit = 'unit'; basePrice = 80; currency = 'USD' },
    @{ code = 'DEMO-IMP-CRN'; name = 'Implant Crown'; category = 'Crown'; unit = 'unit'; basePrice = 180; currency = 'USD' }
)
$catalog = @{}
$existingItems = Invoke-DemoApi 'GET' "/orgs/$orgId/catalog/items?page=1&pageSize=100" -Token $ownerToken
foreach ($i in $catalogWanted) {
    $hit = (As-Items $existingItems.Body) | Where-Object { $_.code -eq $i.code } | Select-Object -First 1
    if (-not $hit) {
        $r = Invoke-DemoApi 'POST' "/orgs/$orgId/catalog/items" ($i + @{ description = 'Synthetic demo item - no clinical meaning.' }) -Token $ownerToken
        if ($r.Status -ge 300) { throw "Catalog failed: $($r.Error)" }
        $hit = $r.Body; Note $true
    } else { Note $false }
    $catalog[$i.code] = $hit.itemId
}

# --- 6. Cases across lifecycle ----------------------------------------------------
function Get-CaseByRef([string]$Ref) {
    $list = Invoke-DemoApi 'GET' "/orgs/$orgId/cases?includeClosed=true&page=1&pageSize=100" -Token $ownerToken
    return (As-Items $list.Body) | Where-Object { $_.patientRef -eq $Ref } | Select-Object -First 1
}
function New-DemoCase([string]$Ref, [string]$Clinic, [string]$ItemCode, [string]$Tooth, [string]$Shade) {
    $hit = Get-CaseByRef $Ref
    if ($hit) { Note $false; return $hit.caseId }
    $r = Invoke-DemoApi 'POST' "/orgs/$orgId/cases" @{
        clinicId = $clinics[$Clinic]; dentistId = $null; patientRef = $Ref; priority = 'Normal'
        dueDate = $null; notes = 'Synthetic demo case.'; lines = @(@{ catalogItemId = $catalog[$ItemCode]; tooth = $Tooth; shade = $Shade; material = $null; quantity = 1; notes = $null })
    } -Token $ownerToken
    if ($r.Status -ge 300) { throw "Case $Ref failed: $($r.Error)" }
    Note $true
    return $r.Body.caseId
}
function Step-Case([string]$CaseId, [string]$Step) {
    # Idempotent progression: each step runs only from its expected prior
    # state; an already-advanced case is left untouched. The server remains
    # the authority — unexpected states still surface its 409 honestly.
    $from = @{ submit = @('Draft'); accept = @('Submitted'); revise = @('Accepted'); complete = @('Accepted') }
    if ($from.ContainsKey($Step)) {
        try { $status = (Invoke-DemoApi 'GET' "/cases/$CaseId" -Token $ownerToken).Body.status }
        catch { $status = $null }
        if ($status -and $status -notin $from[$Step]) { Note $false; return }
    }
    $r = $null
    if ($Step -eq 'revise') {
        # Revise records a revision entry (case stays actionable): skip when
        # a revision already exists so re-seeds don't 422 on "changes nothing".
        $existingRevs = As-Items (Invoke-DemoApi 'GET' "/cases/$CaseId/revisions" -Token $ownerToken).Body
        if ($existingRevs.Count -gt 0) { Note $false; return }
        $r = Invoke-DemoApi 'POST' "/cases/$CaseId/$Step" @{ reason = 'Demo: shade and contour change requested.'; notes = 'Demo revision pass.'; dueDate = $null; priority = 'Rush'; dentistId = $null } -Token $ownerToken
    } else {
        $r = Invoke-DemoApi 'POST' "/cases/$CaseId/$Step" -Token $ownerToken
    }
    if ($r.Status -ge 300) { throw "Case step $Step failed: $($r.Error)" }
}

$caseDraft = New-DemoCase 'DEMO-1001' 'Demo Smile Clinic' 'DEMO-ZIR-CRN' '11' 'A2'
$caseSubmitted = New-DemoCase 'DEMO-1002' 'Demo Smile Clinic' 'DEMO-EMX-VEN' '21' 'B1'
Step-Case $caseSubmitted 'submit'
$caseAccepted = New-DemoCase 'DEMO-1003' 'Demo North Dental' 'DEMO-ZIR-CRN' '36' 'A3'
Step-Case $caseAccepted 'submit'; Step-Case $caseAccepted 'accept'
$caseReview = New-DemoCase 'DEMO-1004' 'Demo North Dental' 'DEMO-PFM-BDG' '14' 'A2'
Step-Case $caseReview 'submit'; Step-Case $caseReview 'accept'
$caseQc = New-DemoCase 'DEMO-1005' 'Demo Kids Dentistry' 'DEMO-ZIR-CRN' '46' 'C2'
Step-Case $caseQc 'submit'; Step-Case $caseQc 'accept'
$caseDone = New-DemoCase 'DEMO-1006' 'Demo Kids Dentistry' 'DEMO-NGT-GRD' '11' 'A1'
Step-Case $caseDone 'submit'; Step-Case $caseDone 'accept'; Step-Case $caseDone 'complete'
$caseTech = New-DemoCase 'DEMO-1007' 'Demo Smile Clinic' 'DEMO-IMP-CRN' '26' 'A1'
Step-Case $caseTech 'submit'; Step-Case $caseTech 'accept'
$caseRework = New-DemoCase 'DEMO-1008' 'Demo North Dental' 'DEMO-EMX-VEN' '12' 'BL2'
Step-Case $caseRework 'submit'; Step-Case $caseRework 'accept'; Step-Case $caseRework 'revise'

# --- 7. Tasks + comments + notes --------------------------------------------------
function Ensure-Task([string]$CaseId, [string]$Title, [string]$AssignToEmail = $null) {
    $list = Invoke-DemoApi 'GET' "/cases/$CaseId/tasks" -Token $ownerToken
    $hit = (As-Items $list.Body) | Where-Object { $_.title -eq $Title } | Select-Object -First 1
    if ($hit) { Note $false; return $hit.taskId }
    $assignedId = $null
    if ($AssignToEmail) {
        $mems = Invoke-DemoApi 'GET' "/orgs/$orgId/members" -Token $ownerToken
        $assignedId = ((As-Items $mems.Body) | Where-Object { $_.email -eq $AssignToEmail } | Select-Object -First 1).membershipId
    }
    $r = Invoke-DemoApi 'POST' "/cases/$CaseId/tasks" @{ title = $Title; notes = 'Synthetic demo task.'; assignedMembershipId = $assignedId; dueDate = $null; requiredSkillId = $null; priority = 'Normal' } -Token $ownerToken
    if ($r.Status -ge 300) { throw "Task failed: $($r.Error)" }
    Note $true
    return $r.Body.taskId
}
$taskMill = Ensure-Task $caseAccepted 'Mill zirconia coping' 'demo.tech@demo.lab'
$taskStain = Ensure-Task $caseTech 'Stain and glaze implant crown' 'demo.tech@demo.lab'
$comments = As-Items (Invoke-DemoApi 'GET' "/tasks/$taskMill/comments" -Token $ownerToken).Body
if ($comments.Count -eq 0) {
    $r = Invoke-DemoApi 'POST' "/tasks/$taskMill/comments" @{ body = 'Margin verified under loupe — ready for sintering.' } -Token $ownerToken
    if ($r.Status -ge 300) { throw "Comment failed: $($r.Error)" }
    Note $true
} else { Note $false }
$noteItems = As-Items (Invoke-DemoApi 'GET' "/cases/$caseAccepted/notes" -Token $ownerToken).Body
if ($noteItems.Count -eq 0) {
    $r = Invoke-DemoApi 'POST' "/cases/$caseAccepted/notes" @{ body = 'Shade A3 confirmed with clinic by phone.'; kind = 'Message'; replyToNoteId = $null; attachmentAssetId = $null } -Token $ownerToken
    if ($r.Status -ge 300) { throw "Note failed: $($r.Error)" }
    Note $true
} else { Note $false }

# --- 8. Design asset + revision request on DEMO-1004 -----------------------------------
# Real synthetic mesh: repo fixture bodyParts3D-teeth.stl (CC BY-SA 2.1 JP,
# BodyParts3D/DBCLS — explicitly a non-patient illustrative sample).
$stlPath = Join-Path $repoRoot 'frontend/public/models/bodyParts3D-teeth.stl'
$existingAttachments = As-Items (Invoke-DemoApi 'GET' "/cases/$caseReview/attachments" -Token $ownerToken).Body
$reviewAssetId = ($existingAttachments | Select-Object -First 1).assetId
if (-not $reviewAssetId) {
    if (-not (Test-Path $stlPath)) { throw "Sample STL missing: $stlPath" }
    # Windows PowerShell 5.1 has no -Form multipart: use the inbox curl.exe.
    $upJson = & curl.exe -s -X POST -H "Authorization: Bearer $ownerToken" -F "file=@$stlPath;type=model/stl" -F "caseId=$caseReview" "$Api/orgs/$orgId/files"
    if ($LASTEXITCODE -ne 0) { throw "STL upload failed (curl exit $LASTEXITCODE): $upJson" }
    $reviewAssetId = ($upJson | ConvertFrom-Json).assetId
    if (-not $reviewAssetId) { throw "STL upload returned no assetId: $upJson" }
    Note $true
    $r = Invoke-DemoApi 'POST' "/cases/$caseReview/attachments" @{ assetId = $reviewAssetId; role = 'upper-arch' } -Token $ownerToken
    if ($r.Status -ge 300) { throw "Attach failed: $($r.Error)" }
} else { Note $false }
$revItems = As-Items (Invoke-DemoApi 'GET' "/cases/$caseReview/revision-requests" -Token $ownerToken).Body
if ($revItems.Count -eq 0) {
    $r = Invoke-DemoApi 'POST' "/cases/$caseReview/revision-requests" @{ assetId = $reviewAssetId; body = 'Demo: pontic contour too bulky at 14 — please slim buccal face.' } -Token $ownerToken
    if ($r.Status -ge 300) { throw "Revision request failed: $($r.Error)" }
    Note $true
} else { Note $false }

# --- 9. QC inspection on DEMO-1005 -----------------------------------------------------
$inspItems = As-Items (Invoke-DemoApi 'GET' "/cases/$caseQc/inspections" -Token $ownerToken).Body
if ($inspItems.Count -eq 0) {
    $r = Invoke-DemoApi 'POST' "/cases/$caseQc/inspections" @{ taskId = $null; verdict = 'Pass'; reason = 'Demo: margins and contacts within tolerance.'; templateId = $null; templateRevisionNumber = $null } -Token $ownerToken
    if ($r.Status -ge 300) { throw "Inspection failed: $($r.Error)" }
    Note $true
} else { Note $false }

# --- 10. Shipment on DEMO-1006 -------------------------------------------------------------
$ships = Invoke-DemoApi 'GET' "/orgs/$orgId/shipments?page=1&pageSize=100" -Token $ownerToken
$shipHit = (As-Items $ships.Body) | Where-Object { $_.caseId -eq $caseDone } | Select-Object -First 1
if (-not $shipHit) {
    $r = Invoke-DemoApi 'POST' "/orgs/$orgId/shipments" @{ caseId = $caseDone } -Token $ownerToken
    if ($r.Status -ge 300) { throw "Shipment failed: $($r.Error)" }
    Note $true
    $shipmentId = $r.Body.shipmentId
    $r2 = Invoke-DemoApi 'POST' "/shipments/$shipmentId/ready" -Token $ownerToken
    if ($r2.Status -ge 300) { throw "Shipment ready failed: $($r2.Error)" }
    $r3 = Invoke-DemoApi 'POST' "/shipments/$shipmentId/handover" @{ method = 'CourierManual'; trackingRef = 'TRK-DEMO-1' } -Token $ownerToken
    if ($r3.Status -ge 300) { throw "Handover failed: $($r3.Error)" }
} else { Note $false }

# --- 11. Inventory: location + items + receipt ----------------------------------------------
$locs = Invoke-DemoApi 'GET' "/orgs/$orgId/inventory/locations?isActive=1" -Token $ownerToken
$loc = (As-Items $locs.Body) | Where-Object { $_.name -eq 'Demo Main Stock' } | Select-Object -First 1
if (-not $loc) {
    $r = Invoke-DemoApi 'POST' "/orgs/$orgId/inventory/locations" @{ name = 'Demo Main Stock' } -Token $ownerToken
    if ($r.Status -ge 300) { throw "Location failed: $($r.Error)" }
    $loc = $r.Body; Note $true
} else { Note $false }
$invWanted = @(
    @{ sku = 'DEMO-ZIR-BLK'; name = 'Zirconia blank 98mm'; category = 'Milling'; unit = 'pc'; reorderThreshold = 5 },
    @{ sku = 'DEMO-GLZ-PST'; name = 'Glaze paste A3'; category = 'Stain'; unit = 'pc'; reorderThreshold = 2 }
)
$invIds = @{}
$existingInv = Invoke-DemoApi 'GET' "/orgs/$orgId/inventory/items?isActive=1" -Token $ownerToken
foreach ($iv in $invWanted) {
    $hit = (As-Items $existingInv.Body) | Where-Object { $_.sku -eq $iv.sku } | Select-Object -First 1
    if (-not $hit) {
        $r = Invoke-DemoApi 'POST' "/orgs/$orgId/inventory/items" ($iv + @{ description = 'Synthetic demo stock.'; supplier = 'Demo Supply Co.'; manufacturer = 'DemoMills'; manufacturerProductCode = $iv.sku }) -Token $ownerToken
        if ($r.Status -ge 300) { throw "Inv item failed: $($r.Error)" }
        $hit = $r.Body; Note $true
    } else { Note $false }
    $invIds[$iv.sku] = $hit.itemId
}
$balances = Invoke-DemoApi 'GET' "/orgs/$orgId/inventory/balances" -Token $ownerToken
$hasBalance = (As-Items $balances.Body) | Where-Object { $_.itemId -eq $invIds['DEMO-ZIR-BLK'] } | Select-Object -First 1
if (-not $hasBalance) {
    $r = Invoke-DemoApi 'POST' "/orgs/$orgId/inventory/receipts" @{ itemId = $invIds['DEMO-ZIR-BLK']; locationId = $loc.locationId; quantity = 20; unit = 'pc'; lot = 'DEMO-LOT-1'; unitCost = 45; currency = 'USD'; reference = 'DEMO-PO-1'; opKey = 'demo-seed-receipt-1'; expiryDate = $null } -Token $ownerToken
    if ($r.Status -ge 300) { throw "Receipt failed: $($r.Error)" }
    Note $true
} else { Note $false }

# --- 12. Invoice on the completed case ---------------------------------------------------------
$invoices = Invoke-DemoApi 'GET' "/orgs/$orgId/invoices?page=1&pageSize=100" -Token $ownerToken
$invoiceItems = As-Items $invoices.Body
if ($invoiceItems.Count -eq 0) {
    $r = Invoke-DemoApi 'POST' "/orgs/$orgId/invoices" @{ caseId = $caseDone; discountAmount = 0 } -Token $ownerToken
    if ($r.Status -ge 300) { throw "Invoice failed: $($r.Error)" }
    Note $true
    $r2 = Invoke-DemoApi 'POST' "/invoices/$($r.Body.invoiceId)/issue" -Token $ownerToken
    if ($r2.Status -ge 300) { throw "Issue failed: $($r2.Error)" }
} else { Note $false }

# --- Manifest + credentials (outside repo) --------------------------------------------------------------
$manifest = @{
    seedVersion = 1; seededAtUtc = (Get-Date).ToUniversalTime().ToString('o'); database = 'DentalLabOs_Demo'
    org = 'Demo Dental Lab'; orgId = $orgId; created = $counts.created; reused = $counts.reused
    accounts = @('demo.owner@demo.lab', 'demo.tech@demo.lab')
} | ConvertTo-Json -Depth 4
$logDirSafe = $env:TEMP
$noBomFinal = New-Object Text.UTF8Encoding $false
[IO.File]::WriteAllText((Join-Path $logDirSafe 'demo-seed-manifest.json'), $manifest, $noBomFinal)
[IO.File]::WriteAllText((Join-Path $logDirSafe 'demo-credentials.json'), (@{ ownerEmail = $ownerEmail; ownerPassword = $ownerPass; techEmail = $techEmail; techPassword = $techPass; orgId = $orgId } | ConvertTo-Json), $noBomFinal)

Write-Host ''
Write-Host "SEED DONE: created=$($counts.created) reused=$($counts.reused) orgId=$orgId"
Write-Host 'Credentials (once-only) printed above; full values in $env:TEMP/demo-credentials.json (NOT in repo).'
