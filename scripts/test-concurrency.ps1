param([string]$BaseUrl='http://localhost:5100',[string]$ApiKey='change-me-pos-api-key')
$body = @{ transactionId='TXN900001'; mobileNumber='9876543210'; operator='Jio'; amount=299 } | ConvertTo-Json
$headers = @{ 'X-API-Key'=$ApiKey; 'Content-Type'='application/json' }
$jobs = 1..2 | ForEach-Object {
    Start-Job -ScriptBlock {
        param($url,$h,$b)
        Invoke-RestMethod -Method Post -Uri "$url/api/recharge" -Headers $h -Body $b
    } -ArgumentList $BaseUrl,$headers,$body
}
$jobs | ForEach-Object { Receive-Job -Job $_ -Wait -AutoRemoveJob }
Write-Host ''
Write-Host 'Now verify in SQL that TXN900001 has exactly one ProviderRequests row.'
