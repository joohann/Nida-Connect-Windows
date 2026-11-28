<#
.SYNOPSIS
    Checks the language files against English (the source language).

.DESCRIPTION
    Strings/en.json is the source. Every other Strings/<lang>.json must have exactly the same keys.

      scripts/i18n.ps1               report missing, empty and extra keys for every language
      scripts/i18n.ps1 new de-AT     create Strings/de-AT.json with every key empty ("")
      scripts/i18n.ps1 fill nl       add only the missing keys to Strings/nl.json, empty

    Empty values fall back to English in the app, so a new language works before it is translated.
    Exits with 1 when a report finds anything, so it can run in CI.
#>
param(
    [ValidateSet('report', 'new', 'fill')]
    [string]$Command = 'report',
    [string]$Language
)

$ErrorActionPreference = 'Stop'
$stringsDir = Join-Path (Split-Path -Parent $PSScriptRoot) 'Strings'
$sourcePath = Join-Path $stringsDir 'en.json'

function Read-Table([string]$path) {
    $table = [ordered]@{}
    $json = [System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8) | ConvertFrom-Json
    foreach ($property in $json.PSObject.Properties) { $table[$property.Name] = [string]$property.Value }
    return $table
}

function ConvertTo-JsonString([string]$value) {
    $builder = New-Object System.Text.StringBuilder
    [void]$builder.Append('"')
    foreach ($c in $value.ToCharArray()) {
        switch ($c) {
            '"' { [void]$builder.Append('\"') }
            '\' { [void]$builder.Append('\\') }
            "`n" { [void]$builder.Append('\n') }
            "`r" { [void]$builder.Append('\r') }
            "`t" { [void]$builder.Append('\t') }
            default {
                if ([int]$c -lt 0x20) { [void]$builder.AppendFormat('\u{0:x4}', [int]$c) }
                else { [void]$builder.Append($c) }
            }
        }
    }
    [void]$builder.Append('"')
    return $builder.ToString()
}

# Writes keys sorted, two-space indent, UTF-8 without BOM, like the files in the repository.
function Write-Table($table, [string]$path) {
    [string[]]$keys = @($table.Keys)
    [Array]::Sort($keys, [StringComparer]::Ordinal)
    $lines = for ($i = 0; $i -lt $keys.Count; $i++) {
        $comma = if ($i -lt $keys.Count - 1) { ',' } else { '' }
        '  {0}: {1}{2}' -f (ConvertTo-JsonString $keys[$i]), (ConvertTo-JsonString $table[$keys[$i]]), $comma
    }
    $text = "{`n" + ($lines -join "`n") + "`n}`n"
    [System.IO.File]::WriteAllText($path, $text, (New-Object System.Text.UTF8Encoding $false))
}

$source = Read-Table $sourcePath

switch ($Command) {
    'new' {
        if (-not $Language) { throw 'Language code missing, for example: scripts/i18n.ps1 new de-AT' }
        $path = Join-Path $stringsDir "$Language.json"
        if (Test-Path $path) { throw "$path already exists. Use 'fill' to add missing keys." }
        $table = [ordered]@{}
        foreach ($key in $source.Keys) { $table[$key] = '' }
        Write-Table $table $path
        Write-Output "Created $path with $($table.Count) empty keys."
    }
    'fill' {
        if (-not $Language) { throw 'Language code missing, for example: scripts/i18n.ps1 fill nl' }
        $path = Join-Path $stringsDir "$Language.json"
        $table = Read-Table $path
        $added = 0
        foreach ($key in $source.Keys) {
            if (-not $table.Contains($key)) { $table[$key] = ''; $added++ }
        }
        Write-Table $table $path
        Write-Output "Added $added missing keys, empty, to $path."
    }
    'report' {
        $status = 0
        foreach ($file in Get-ChildItem $stringsDir -Filter '*.json' | Sort-Object Name) {
            $lang = $file.BaseName
            if ($lang -eq 'en') { continue }
            $table = Read-Table $file.FullName
            $missing = @($source.Keys | Where-Object { -not $table.Contains($_) })
            $empty = @($table.Keys | Where-Object { $source.Contains($_) -and $table[$_] -eq '' })
            $extra = @($table.Keys | Where-Object { -not $source.Contains($_) })
            if ($missing.Count + $empty.Count + $extra.Count -eq 0) {
                Write-Output "[$lang] complete"
                continue
            }
            $status = 1
            if ($missing.Count) { Write-Output "[$lang] missing:"; $missing | ForEach-Object { "  - $_" } }
            if ($empty.Count) { Write-Output "[$lang] empty (falls back to EN):"; $empty | ForEach-Object { "  - $_" } }
            if ($extra.Count) { Write-Output "[$lang] not in EN:"; $extra | ForEach-Object { "  - $_" } }
        }
        exit $status
    }
}
