param([string]$BaseUrl='http://localhost:5100',[string]$ApiKey='change-me-pos-api-key')
$body1 = @{ transactionId='TXNCARD9001'; cardNumber='987654321001'; mobileNumber='9876543210' } | ConvertTo-Json
$body2 = @{ transactionId='TXNCARD9002'; cardNumber='987654321001'; mobileNumber='9876543210' } | ConvertTo-Json
$headers = @{ 'X-API-Key'=$ApiKey; 'Content-Type'='application/json' }
$jobs = @(
    Start-Job -ScriptBlock { param($url,$h,$b) Invoke-RestMethod -Method Post -Uri "$url/api/cards/redeem" -Headers $h -Body $b } -ArgumentList $BaseUrl,$headers,$body1,
    Start-Job -ScriptBlock { param($url,$h,$b) Invoke-RestMethod -Method Post -Uri "$url/api/cards/redeem" -Headers $h -Body $b } -ArgumentList $BaseUrl,$headers,$body2
)
foreach($job in $jobs) { try { Receive-Job -Job $job -Wait -AutoRemoveJob } catch { Write-Host $_.Exception.Message } }
Write-Host ''
Write-Host 'Verify in SQL: SELECT CardNumber,Status,ReservedTransactionId,UsedTransactionId FROM dbo.RechargeCards WHERE CardNumber=''987654321001'';'
