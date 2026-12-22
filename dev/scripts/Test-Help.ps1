[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
& (Join-Path $PSScriptRoot 'Build-Help.ps1')
$topics = Get-Content -LiteralPath (Join-Path $repo 'docs/help-topics.json') -Raw | ConvertFrom-Json -AsHashtable
$code = (Get-ChildItem (Join-Path $repo 'src/NlcsLegenda.Plugin') -Filter '*.cs' | Get-Content -Raw) -join "`n"
$attributes = [regex]::Matches($code, '\[CommandMethod\("NLCS_LEGENDA", "(NLCS\w+)", null, CommandFlags\.\w+, null, "help-\1.html", ""\)\]')
function Test-Commands([string]$Source, [string[]]$Names) {
    $expected = $topics.commands.Keys | Sort-Object
    $delta = Compare-Object $expected ($Names | Sort-Object) -CaseSensitive
    if ($delta) { throw "Afwijkende commando's in $Source. Controleer $($delta.InputObject -join ', ')." }
}

Test-Commands 'CommandMethod' ($attributes | ForEach-Object { $_.Groups[1].Value })
$manual = Get-Content -LiteralPath (Join-Path $repo 'docs/handleiding.md') -Raw
$links = [regex]::Matches($manual, '\| \[`(NLCS\w+)`\]\(([^)]+)\) \|')
Test-Commands 'handleiding' ($links | ForEach-Object { $_.Groups[1].Value })
foreach ($link in $links) {
    $name = $link.Groups[1].Value
    $address = $link.Groups[2].Value
    $topic = $address -replace '^#', 'handleiding--' -replace '\.md#', '--'
    if ($topic -cne $topics.commands[$name]) { throw "Commando $name verwijst naar een ander onderwerp dan F1." }
}
[xml]$manifest = Get-Content -LiteralPath (Join-Path $repo 'deploy/NlcsLegenda.bundle/PackageContents.xml') -Raw
$commands = $manifest.ApplicationPackage.Components.ComponentEntry.Commands.Command
Test-Commands 'PackageContents.xml' $commands.Global
foreach ($command in $commands) {
    if (!$topics.commands.ContainsKey($command.Global) -or $command.HelpTopic -cne ('#' + $command.Global)) { throw "Verkeerde bundelhulp: $($command.Global)" }
}
$path = Join-Path $repo 'artifacts/help/NlcsLegenda.html'
$first = (Get-FileHash -LiteralPath $path).Hash
foreach ($entry in @('handleiding') + @($topics.commands.Keys) + @($topics.Values | ForEach-Object { $_.Values }) | Sort-Object -Unique) {
    $redirect = Get-Content -LiteralPath (Join-Path (Split-Path $path) ('help-' + $entry + '.html')) -Raw
    if (!$redirect.Contains('url=NlcsLegenda.html#' + $entry + '"')) { throw "Verkeerde doorverwijzing: $entry" }
}
& (Join-Path $PSScriptRoot 'Build-Help.ps1')
if ((Get-FileHash -LiteralPath $path).Hash -ne $first) { throw 'Dezelfde bronnen leveren verschillende hulpbestanden op.' }
$html = Get-Content -LiteralPath $path -Raw
if ($html -match '(src|srcset)="https?://' -or $html -match '<link\b' -or $html -match '\{\{(VERSION|CONTENT|NAV)\}\}') { throw 'Offline bestand is onvolledig.' }
Write-Host "HELP PASS: commando's, onderwerpen, interne links, afbeeldingen en reproduceerbare uitvoer."
