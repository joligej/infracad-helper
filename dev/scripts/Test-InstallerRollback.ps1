[CmdletBinding()]
param([string]$OutputDirectory)

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$id = [Guid]::NewGuid().ToString('N')
$artifacts = Join-Path $repo 'artifacts'
if (!$OutputDirectory) { $OutputDirectory = Join-Path $artifacts "installer-rollback/$id" }
$work = [IO.Path]::GetFullPath($OutputDirectory)
if (!$work.StartsWith($artifacts + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Testmap moet onder artifacts staan.'
}
if (Test-Path -LiteralPath $work) { throw 'Gebruik een nieuwe testmap.' }
New-Item -ItemType Directory -Path $work -Force | Out-Null

[xml]$source = Get-Content -LiteralPath (Join-Path $repo 'deploy/installer/Package.wxs') -Raw
$upgrade = $source.Wix.Package.MajorUpgrade
if ($upgrade.Schedule -ne 'afterInstallExecute') {
    throw 'Controleer wanneer de installer de vorige versie verwijdert.'
}

$products = @{}
foreach ($name in 'old', 'failure', 'new') { $products[$name] = [Guid]::NewGuid().ToString('B') }
$upgradeCode = [Guid]::NewGuid().ToString('B')
$component = [Guid]::NewGuid().ToString('B')
$helpComponent = [Guid]::NewGuid().ToString('B')
$oldComponent = [Guid]::NewGuid().ToString('B')
$registry = "Software\NlcsLegendaInstallerTests\$id"
$folder = Join-Path $env:LOCALAPPDATA "NlcsLegenda/InstallerTests/$id"
$target = Join-Path $folder 'value.dll'
$oldPage = Join-Path $folder 'oud.html'
$helpFile = Join-Path $folder 'help.html'

function Build-TestPackage([string]$name, [string]$version) {
    $project = Join-Path $work "$name-build"
    New-Item -ItemType Directory -Path $project | Out-Null
    @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net8.0</TargetFramework>
    <AssemblyName>Payload</AssemblyName>
    <Version>$version</Version>
  </PropertyGroup>
</Project>
"@ | Set-Content -LiteralPath (Join-Path $project 'Payload.csproj')
    Set-Content -LiteralPath (Join-Path $project 'Value.cs') -Value "public static class Marker { public const string Value = ""$name""; }"
    dotnet build (Join-Path $project 'Payload.csproj') -c Release --nologo -v quiet
    if ($LASTEXITCODE) { throw 'Proefbestand niet gebouwd.' }
    $payload = Join-Path $project 'bin/Release/net8.0/Payload.dll'
    Copy-Item -LiteralPath $payload -Destination (Join-Path $work "$name.dll")
    Set-Content -LiteralPath (Join-Path $work "$name.html") -Value "Hulp $name" -Encoding utf8

    $path = [Security.SecurityElement]::Escape($work)
    $page = ''
    if ($name -eq 'old') {
        $page = @"
      <Component Directory="Target" Guid="$oldComponent">
        <RegistryValue Root="HKCU" Key="$registry" Name="Old" Type="integer" Value="1" KeyPath="yes" />
        <File Source="$path\old.html" Id="OldPage" Name="oud.html" />
      </Component>
"@
    }
    $extra = ''
    if ($name -eq 'failure') {
        $extra = @"
    <CustomAction Id="FailAfterFiles" Directory="Target" Execute="deferred" Impersonate="yes" Return="check"
                  ExeCommand="&quot;[SystemFolder]WindowsPowerShell\v1.0\powershell.exe&quot; -NoProfile -NonInteractive -WindowStyle Hidden -Command &quot;exit 1&quot;" />
    <InstallExecuteSequence>
      <Custom Action="FailAfterFiles" After="InstallFiles" Condition="NLCS_TEST_FAIL = 1 AND NOT REMOVE" />
    </InstallExecuteSequence>
"@
    }
    $file = Join-Path $work "$name.wxs"
    @"
<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs">
  <Package Name="NLCS installerproef $id" Manufacturer="NLCS test" Version="$version" Scope="perUser"
           ProductCode="$($products[$name])" UpgradeCode="$upgradeCode" Compressed="yes">
    $($upgrade.OuterXml)
    <MediaTemplate EmbedCab="yes" />
    <StandardDirectory Id="LocalAppDataFolder">
      <Directory Id="Root" Name="NlcsLegenda">
        <Directory Id="Tests" Name="InstallerTests">
          <Directory Id="Target" Name="$id" />
        </Directory>
      </Directory>
    </StandardDirectory>
    <Feature Id="Main">
      <Component Directory="Target" Guid="$component">
        <RegistryValue Root="HKCU" Key="$registry" Name="Installed" Type="integer" Value="1" KeyPath="yes" />
        <File Source="$path\$name.dll" Id="Payload" Name="value.dll" />
      </Component>
      <Component Directory="Target" Guid="$helpComponent">
        <RegistryValue Root="HKCU" Key="$registry" Name="Help" Type="integer" Value="1" KeyPath="yes" />
        <File Source="$path\$name.html" Id="Help" Name="help.html" />
      </Component>
$page
    </Feature>
$extra
  </Package>
</Wix>
"@ | Set-Content -LiteralPath $file
    & wix build $file -arch x64 -o (Join-Path $work "$name.msi")
    if ($LASTEXITCODE) { throw "Testinstaller $name niet gebouwd." }
}

function Install-TestPackage([string]$name) {
    $package = Join-Path $work "$name.msi"
    $log = Join-Path $work "$name.log"
    $arguments = @('/i', ('"{0}"' -f $package), '/qn', '/norestart', 'MSIRESTARTMANAGERCONTROL=Disable', '/l*v', ('"{0}"' -f $log))
    if ($name -eq 'failure') { $arguments += 'NLCS_TEST_FAIL=1' }
    $process = Start-Process (Join-Path $env:SystemRoot 'System32/msiexec.exe') -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
    return $process.ExitCode
}

$installer = New-Object -ComObject WindowsInstaller.Installer

function Get-TestProductState([string]$name) {
    $installer.GetType().InvokeMember('ProductState', 'GetProperty', $null, $installer, @($products[$name]))
}

function Assert-TestInstallation([string]$name) {
    foreach ($product in $products.Keys) {
        $state = Get-TestProductState $product
        $expected = if ($name -eq $product) { 5 } else { -1 }
        if ($state -ne $expected) { throw "Registratie van $product na $name heeft status $state, verwacht $expected." }
    }
    $key = Get-Item -LiteralPath "HKCU:\$registry"
    if ($key.GetValue('Installed') -ne 1 -or $key.GetValue('Help') -ne 1) {
        throw "De testregistratie is onvolledig na $name."
    }
    if (($key.GetValue('Old') -eq 1) -ne ($name -eq 'old') -or
        (Test-Path -LiteralPath $oldPage) -ne ($name -eq 'old')) {
        throw "Onjuiste oude hulppagina na $name."
    }
    foreach ($file in @($target, $helpFile)) {
        $source = Join-Path $work ($name + [IO.Path]::GetExtension($file))
        if ((Get-FileHash -LiteralPath $file).Hash -ne (Get-FileHash -LiteralPath $source).Hash) {
            throw "Verkeerde inhoud na $name in $file."
        }
    }
}

try {
    Build-TestPackage old '1.0.0'
    Build-TestPackage failure '2.0.0'
    Build-TestPackage new '2.0.0'
    if ((Install-TestPackage old) -ne 0) { throw 'Oude proefversie niet geïnstalleerd.' }
    Assert-TestInstallation old
    $failure = Install-TestPackage failure
    $failureLog = Join-Path $work 'failure.log'
    if ($failure -ne 1603 -or !(Select-String -LiteralPath $failureLog -SimpleMatch '1722 2: FailAfterFiles' -Quiet)) {
        throw 'De bedoelde installatiefout is niet opgetreden.'
    }
    Assert-TestInstallation old
    if ((Install-TestPackage new) -ne 0) { throw 'Gewone upgrade niet voltooid.' }
    Assert-TestInstallation new
}
finally {
    $errors = @()
    try {
        foreach ($name in 'new', 'failure', 'old') {
            if ((Get-TestProductState $name) -eq -1) { continue }
            $log = Join-Path $work "remove-$name.log"
            $arguments = @('/x', $products[$name], '/qn', '/norestart', 'MSIRESTARTMANAGERCONTROL=Disable', '/l*v', ('"{0}"' -f $log))
            $process = Start-Process (Join-Path $env:SystemRoot 'System32/msiexec.exe') -ArgumentList $arguments -WindowStyle Hidden -Wait -PassThru
            if ($process.ExitCode -notin @(0, 1605) -or (Get-TestProductState $name) -ne -1) {
                $errors += "Opruimen van $name mislukt. Zie $log."
            }
        }
        if (Test-Path -LiteralPath "HKCU:\$registry") {
            $errors += "De testsleutel HKCU:\$registry is achtergebleven."
        }
        if ((Test-Path -LiteralPath $target) -or (Test-Path -LiteralPath $helpFile) -or (Test-Path -LiteralPath $oldPage)) {
            $errors += "Er zijn proefbestanden achtergebleven in $(Split-Path -Parent $target)."
        }
    }
    finally { [void][Runtime.InteropServices.Marshal]::FinalReleaseComObject($installer) }
    if ($errors.Count) { throw ($errors -join ' ') }
}

@{
    passed = $true
    rollbackExit = $failure
    oldRestored = $true
    upgradeSucceeded = $true
    removed = $true
    isolatedProduct = $id
} |
    ConvertTo-Json | Set-Content -LiteralPath (Join-Path $work 'result.json')
Write-Output 'INSTALLER PASS: DLL, hulpbestand en registratie hersteld. Upgrade en verwijdering geslaagd.'
