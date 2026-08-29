param([string]$Server='localhost')
$ErrorActionPreference='Stop'
sqlcmd -S $Server -E -i "$PSScriptRoot\..\sql\01_database.sql"
sqlcmd -S $Server -E -d TelecomRechargeDb -i "$PSScriptRoot\..\sql\02_procedures.sql"
Write-Host 'Database setup complete.'
