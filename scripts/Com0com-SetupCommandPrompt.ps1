#Requires -Version 5.1
<#
.SYNOPSIS
  Opens an elevated PowerShell window with the working directory set to the com0com install
  folder (where com0com.inf lives). Use this when setupc fails with:
  SetupOpenInfFile(...\com0com.inf) ERROR: 2 — The system cannot find the file specified.

.EXAMPLE
  .\scripts\Com0com-SetupCommandPrompt.ps1
#>
$ErrorActionPreference = 'Stop'

function Get-Com0comInstallDir {
    $candidates = @(
        (Join-Path ${env:ProgramFiles(x86)} 'com0com'),
        (Join-Path $env:ProgramFiles 'com0com')
    )
    foreach ($d in $candidates) {
        if (Test-Path -LiteralPath (Join-Path $d 'com0com.inf')) {
            return $d
        }
    }
    return $null
}

$dir = Get-Com0comInstallDir
if (-not $dir) {
    Write-Error "com0com does not appear to be installed (com0com.inf not found under Program Files). Install com0com first."
}

$ps = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
Start-Process -FilePath $ps -Verb RunAs -WorkingDirectory $dir -ArgumentList '-NoExit'
