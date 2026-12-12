$ErrorActionPreference = 'Stop'
$base = 'http://localhost:5080'
$notify = 'http://localhost:5081'
function Post($path, $body) { Invoke-RestMethod -Method Post -Uri "$base$path" -ContentType 'application/json' -Body ($body | ConvertTo-Json) }
function Assert($condition, $text) { if (-not $condition) { throw "FAIL: $text" }; Write-Host "PASS: $text" }
function ExpectError($path,$body,$expected) {
    $actual=200
    try { $null=Post $path $body } catch { if ($_.Exception.Response) { $actual=[int]$_.Exception.Response.StatusCode } else { throw } }
    Assert ($actual -eq $expected) "HTTP $expected for $path (actual $actual)"
}
$null=Invoke-RestMethod "$base/health"; $null=Invoke-RestMethod "$notify/health"
$creator="Creator-"+[guid]::NewGuid().ToString('N'); $approver="Approver-"+[guid]::NewGuid().ToString('N')
$d=Post '/documents' @{title='Smoke approved';content='Test';creator=$creator;approver=$approver}
Assert ($d.status -eq 'Draft') 'Create Draft'
ExpectError "/documents/$($d.id)/approve" @{actor=$approver} 409
ExpectError "/documents/$($d.id)/submit" @{actor=$approver} 403
$d=Post "/documents/$($d.id)/submit" @{actor=$creator;note='Submit'}
Assert ($d.status -eq 'Submitted') 'Submit'
$d=Post "/documents/$($d.id)/approve" @{actor=$approver;note='Approve'}
Assert ($d.status -eq 'Approved') 'Approve'
ExpectError "/documents/$($d.id)/reject" @{actor=$approver;note='No'} 409
$h=Invoke-RestMethod "$base/documents/$($d.id)/history"
Assert (@($h).Count -eq 3) 'History count 3'
$docs=Invoke-RestMethod "$base/documents?status=Approved&handler=$approver"
Assert (@($docs).Count -eq 1) 'Filter by status and handler'
$r=Post '/documents' @{title='Smoke rejected';creator=$creator;approver=$approver}
$r=Post "/documents/$($r.id)/submit" @{actor=$creator}
ExpectError "/documents/$($r.id)/reject" @{actor=$approver} 400
$r=Post "/documents/$($r.id)/reject" @{actor=$approver;note='Missing info'}
Assert ($r.status -eq 'Rejected') 'Reject'
$found=$false
for($i=0;$i -lt 30;$i++) {
    $items=Invoke-RestMethod "$notify/notifications?user=$creator"
    if (@($items | Where-Object {$_.documentId -eq $d.id -or $_.documentId -eq $r.id}).Count -eq 4) {$found=$true;break}
    Start-Sleep -Seconds 1
}
Assert $found 'Four events delivered to creator'
Write-Host 'All smoke checks passed.'
