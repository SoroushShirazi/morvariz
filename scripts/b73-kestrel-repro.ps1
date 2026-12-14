# Batch73 T3: Kestrel standalone-401 reproduction (Test DB only, synthetic user).
# Mirrors Batch58 transcript + Batch63 mechanism check on the CURRENT tree:
#  1. register -> confirm -> login (memberless, ~300 chars)
#  2. memberless GET /orgs/{id} -> expect 401 authentication.failed (mechanism control)
#  3. POST /orgs (memberless) -> 201
#  4. login with organizationId -> bound token (~781 chars), requiresSelection false
#  5. bound GET /orgs/{id} -> 200 (Batch58 instance would 401 here)
# Prints status codes + token lengths only (never tokens). Test DB only.

$ErrorActionPreference = 'Stop'
$API = 'http://127.0.0.1:5199/api/v1'
$stamp = Get-Date -Format 'HHmmss'
$user = "k73-$stamp"
$email = "k73-$stamp@lab.test"
$pw = 'K73Str0ngPassw0rd!'

$reg = Invoke-RestMethod -Uri "$API/auth/register" -Method Post -ContentType 'application/json' `
  -Body (@{ userName = $user; email = $email; password = $pw } | ConvertTo-Json)
Write-Output "REGISTER: ok userId=$($reg.userId)"

$inbox = Join-Path (Get-Location) 'src/DentalLab.Api/bin/Debug/net10.0/dev-inbox'
$uid = $reg.userId -replace '-', ''
$file = Get-ChildItem $inbox -Filter "confirm-*$uid*" | Sort-Object LastWriteTime | Select-Object -Last 1
if (-not $file) { throw "no confirm file for user $user" }
$text = Get-Content $file.FullName -Raw
if ($text -notmatch 'Token: (\S+)') { throw 'no confirm token in dev-inbox' }
$ctok = $Matches[1]
Invoke-RestMethod -Uri "$API/auth/email/confirm" -Method Post -ContentType 'application/json' `
  -Body (@{ userId = $reg.userId; token = $ctok } | ConvertTo-Json) | Out-Null
Write-Output 'CONFIRM: ok'

$login1 = Invoke-RestMethod -Uri "$API/auth/login" -Method Post -ContentType 'application/json' `
  -Body (@{ userOrEmail = $user; password = $pw } | ConvertTo-Json)
$t1 = $login1.tokens.accessToken
Write-Output ("LOGIN1: requiresSelection=$($login1.requiresSelection) tokenLen=$($t1.Length)")

try {
  Invoke-RestMethod -Uri "$API/orgs/00000000-0000-0000-0000-000000000000" -Headers @{ Authorization = "Bearer $t1" } | Out-Null
  Write-Output 'MEMBERLESS-READ: UNEXPECTED 200'
} catch {
  $code = $_.Exception.Response.StatusCode.value__
  $reader = New-Object System.IO.StreamReader($_.Exception.Response.GetResponseStream())
  $body = $reader.ReadToEnd()
  $reader.Close()
  Write-Output "MEMBERLESS-READ: $code body=$($body.Substring(0, [Math]::Min(160, $body.Length)))"
}

$org = Invoke-RestMethod -Uri "$API/orgs" -Method Post -ContentType 'application/json' `
  -Headers @{ Authorization = "Bearer $t1" } -Body (@{ legalName = 'K73 Lab'; timeZone = 'UTC' } | ConvertTo-Json)
Write-Output "CREATE-ORG: ok orgId=$($org.orgId)"

$login2 = Invoke-RestMethod -Uri "$API/auth/login" -Method Post -ContentType 'application/json' `
  -Body (@{ userOrEmail = $user; password = $pw; organizationId = $org.orgId } | ConvertTo-Json)
$t2 = $login2.tokens.accessToken
Write-Output ("LOGIN2: requiresSelection=$($login2.requiresSelection) tokenLen=$($t2.Length)")

try {
  $got = Invoke-RestMethod -Uri "$API/orgs/$($org.orgId)" -Headers @{ Authorization = "Bearer $t2" }
  Write-Output "BOUND-READ: 200 legalName=$($got.legalName)"
} catch {
  Write-Output ("BOUND-READ: FAILED " + $_.Exception.Response.StatusCode.value__)
}
