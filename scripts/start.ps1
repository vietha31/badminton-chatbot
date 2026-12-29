param(
    [int]$Port = -1,
    [string]$DataDir = "",
    [string]$Passcode = "",
    [string]$PublicDir = "",
    [switch]$LoopbackOnly
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectRoot = Split-Path -Parent $scriptDir
$srcDir = Join-Path $projectRoot "src"

if ($Port -ge 0) {
    $env:PORT = [string]$Port
} elseif ([string]::IsNullOrWhiteSpace($env:PORT)) {
    $env:PORT = "8080"
}

if (-not [string]::IsNullOrWhiteSpace($DataDir)) {
    $env:DATA_DIR = $DataDir
} elseif ([string]::IsNullOrWhiteSpace($env:DATA_DIR)) {
    $env:DATA_DIR = Join-Path $projectRoot "data"
}

if (-not [string]::IsNullOrWhiteSpace($Passcode)) {
    $env:TEACHER_PASSCODE = $Passcode
} elseif ([string]::IsNullOrWhiteSpace($env:TEACHER_PASSCODE)) {
    $env:TEACHER_PASSCODE = "giaovien10"
}

if (-not [string]::IsNullOrWhiteSpace($PublicDir)) {
    $env:PUBLIC_DIR = $PublicDir
} elseif ([string]::IsNullOrWhiteSpace($env:PUBLIC_DIR)) {
    $env:PUBLIC_DIR = Join-Path $projectRoot "public"
}

if ($LoopbackOnly.IsPresent) {
    $env:LOOPBACK_ONLY = "true"
}

if (-not ([System.Management.Automation.PSTypeName]"BadmintonChatbot.Program").Type) {
    $csFiles = Get-ChildItem -Path $srcDir -Filter "*.cs" | Sort-Object Name | ForEach-Object { $_.FullName }
    if ($null -eq $csFiles -or $csFiles.Count -eq 0) {
        throw "Khong tim thay ma nguon C# trong thu muc: $srcDir"
    }

    $cp = New-Object System.CodeDom.Compiler.CompilerParameters
    $cp.GenerateInMemory = $true
    $cp.CompilerOptions = "/codepage:65001"
    [void]$cp.ReferencedAssemblies.Add("System.dll")
    [void]$cp.ReferencedAssemblies.Add("System.Core.dll")
    [void]$cp.ReferencedAssemblies.Add("System.Runtime.Serialization.dll")
    [void]$cp.ReferencedAssemblies.Add("System.Xml.dll")

    Add-Type -Path $csFiles -CompilerParameters $cp
}

$exitCode = [BadmintonChatbot.Program]::Main([string[]]@())
exit $exitCode
