param(
    [Parameter(Mandatory)][string]$EditorRoot,
    [switch]$WorkingTree
)

$ErrorActionPreference = 'Stop'

function Get-SkillDigest([string]$FileName) {
    # A PS 5 subprocess spawned from PS 7 may inherit an incompatible PSModulePath.
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $inputFile = [IO.File]::OpenRead($FileName)
        try { return [BitConverter]::ToString($sha.ComputeHash($inputFile)).Replace('-', '').ToLowerInvariant() }
        finally { $inputFile.Dispose() }
    }
    finally { $sha.Dispose() }
}

function Test-SkillMirror([string]$Source, [string]$Destination) {
    if (!(Test-Path -LiteralPath $Destination -PathType Container)) { return $false }
    $expected = @(Get-ChildItem -LiteralPath $Source -Recurse -File -Force)
    $actual = @(Get-ChildItem -LiteralPath $Destination -Recurse -Force)
    if ($actual | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }) {
        throw "Linked entry in skill mirror: $Destination"
    }
    if (@($actual | Where-Object { !$_.PSIsContainer }).Count -ne $expected.Count) { return $false }
    foreach ($file in $expected) {
        $target = Join-Path $Destination $file.FullName.Substring($Source.Length + 1)
        if (!(Test-Path -LiteralPath $target -PathType Leaf) -or
            (Get-SkillDigest $file.FullName) -ne (Get-SkillDigest $target)) {
            return $false
        }
    }
    return $true
}

$editor = [IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($EditorRoot))
$canonical = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
if ($editor.TrimEnd('\', '/') -eq $canonical) {
    throw 'Choose an editor package directory distinct from the DeepCore checkout.'
}

$skills = @('deepcore-fullstack', 'deepcore-battle-authoring', 'deepcore-battle-extension', 'deepeditor-content-workflow', 'deepeditor-project-integration')
$index = Join-Path $canonical '.agents/deepcore-snapshot'
$offline = (Test-Path -LiteralPath $index -PathType Leaf) -and !(Test-Path -LiteralPath (Join-Path $canonical '.git'))
if ($offline) {
    if ($WorkingTree) { throw 'WorkingTree requires a DeepCore Git checkout.' }
    $items = Get-Content -LiteralPath $index -Encoding UTF8
    if ($items[0] -notmatch '^[a-f0-9]{64}$') { throw 'Invalid DeepCore snapshot index.' }
    $revision = 'snapshot-' + $items[0]
    $guideAtRevision = Get-Content -LiteralPath (Join-Path $canonical 'AGENTS.md') -Encoding UTF8
} else {
    $revision = git -C $canonical rev-parse --verify HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Cannot resolve the DeepCore revision.' }
    if ($WorkingTree) {
        $guideAtRevision = Get-Content -LiteralPath (Join-Path $canonical 'AGENTS.md') -Encoding UTF8
    } else {
        $guideAtRevision = git -C $canonical show "${revision}:AGENTS.md"
        if ($LASTEXITCODE -ne 0) { throw "Cannot read the public skill index at $revision." }
    }
}
foreach ($optional in @('deepcore-framework-guide', 'deepeditor-mcp')) {
    if ($guideAtRevision -like "*.agents/skills/$optional/SKILL.md*") { $skills += $optional }
}
$paths = foreach ($name in $skills) { ".agents/skills/$name" }
$agents = Join-Path $editor '.agents'
$published = Join-Path $agents 'skills'
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('deepcore-export-' + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($scratch) | Out-Null
try {
    $snapshot = Join-Path $scratch 'snapshot'
    if ($offline -or $WorkingTree) {
        if ($WorkingTree) {
            # Include new files without staging. Exclude ignored build outputs and caches.
            $encoding = [Console]::OutputEncoding
            try {
                [Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
                [string[]]$entries = git -C $canonical -c core.quotepath=false ls-files --cached --others --exclude-standard -- @paths
                if ($LASTEXITCODE -ne 0) { throw 'Cannot enumerate local DeepCore skills.' }
            } finally { [Console]::OutputEncoding = $encoding }
            [Array]::Sort($entries, [StringComparer]::Ordinal)
            $manifest = [Text.StringBuilder]::new()
        } else {
            $entries = $items | Select-Object -Skip 1
        }
        foreach ($item in $entries) {
            if ($item -notmatch '^\.agents/skills/(deepcore-|deepeditor-)' -or
                $item -match '(^|/)\.\.(/|$)|[:\\]') { throw "Invalid skill entry $item." }
            if ($item.Split('/')[2] -notin $skills) { continue }
            $source = Join-Path $canonical $item
            if ($WorkingTree -and !(Test-Path -LiteralPath $source -PathType Leaf)) { continue }
            if ((Get-Item -LiteralPath $source -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
                throw "Cannot publish linked skill input: $source"
            }
            $destination = Join-Path $snapshot $item
            [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination)) | Out-Null
            [IO.File]::Copy($source, $destination)
            if ($WorkingTree) {
                $hash = Get-SkillDigest $destination
                [void]$manifest.Append("$item`0$hash`n")
            }
        }
        if ($WorkingTree) {
            $sha = [Security.Cryptography.SHA256]::Create()
            try {
                $bytes = $sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($manifest.ToString()))
                $revision = 'worktree-' + $revision + '-' + [BitConverter]::ToString($bytes).Replace('-', '').ToLowerInvariant()
            } finally { $sha.Dispose() }
        }
    } else {
        $zip = Join-Path $scratch 'skills.zip'
        git -C $canonical -c core.autocrlf=false -c core.eol=lf archive --format=zip "--output=$zip" $revision -- AGENTS.md @paths
        if ($LASTEXITCODE -ne 0) { throw "Cannot export skills at $revision." }
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        [IO.Compression.ZipFile]::ExtractToDirectory($zip, $snapshot)
    }
    foreach ($path in $paths) {
        if (!(Test-Path -LiteralPath (Join-Path $snapshot "$path/SKILL.md") -PathType Leaf)) {
            throw "Missing skill entry at $path in $revision."
        }
    }

    # Only the listed public skill directories are mirrors. Other skills belong to the game.
    $legacy = Join-Path $published 'deepcore-init'
    $managed = @($editor, $agents, $published, $legacy) + @($paths | ForEach-Object { Join-Path $editor $_ })
    foreach ($directory in $managed) {
        if ((Test-Path -LiteralPath $directory) -and
            ((Get-Item -LiteralPath $directory -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "Cannot publish through a directory link: $directory"
        }
    }
    [IO.Directory]::CreateDirectory($published) | Out-Null
    $lock = [IO.FileStream]::new((Join-Path $agents 'deepcore-export.lock'),
        [IO.FileMode]::OpenOrCreate, [IO.FileAccess]::Write, [IO.FileShare]::None, 4096, [IO.FileOptions]::DeleteOnClose)
    try {
        # A failed or interrupted copy must not advertise a complete release.
        $stamp = Join-Path $agents 'deepcore-revision'
        if ('deepeditor-mcp' -notin $skills -and (Test-Path -LiteralPath (Join-Path $published 'deepeditor-mcp'))) {
            if ((Test-Path -LiteralPath $stamp -PathType Leaf) -and
                (Get-Content -LiteralPath $stamp -Raw) -match '^worktree-') {
                Write-Warning "DeepCore $revision predates MCP. Keeping the development mirror. Use -WorkingTree to refresh."
                return
            }
            throw "DeepCore $revision predates MCP. Choose a clean editor directory to avoid mixing releases."
        }
        # Retire only a previously published mirror, never a linked directory.
        if (Test-Path -LiteralPath $legacy) {
            if (!(Test-Path -LiteralPath $stamp -PathType Leaf) -or
                !(Test-Path -LiteralPath (Join-Path $legacy 'SKILL.md') -PathType Leaf) -or
                (Get-ChildItem -LiteralPath $legacy -Force -Recurse -Attributes ReparsePoint)) {
                throw "Review unmanaged or linked skill directory before export: $legacy"
            }
            Remove-Item -LiteralPath $legacy -Recurse -Force
        }
        # Editors and skill indexers may hold unchanged files open. Never rewrite identical packages.
        $changed = foreach ($path in $paths) {
            if (!(Test-SkillMirror (Join-Path $snapshot $path) (Join-Path $editor $path))) { $path }
        }
        if ($changed) { [IO.File]::Delete($stamp) }
        foreach ($path in $changed) {
            $from = Join-Path $snapshot $path
            $to = Join-Path $editor $path
            $log = robocopy $from $to /MIR /IS /IT /IM /XJ /R:3 /W:1 /NFL /NDL /NJH /NJS /NP
            $code = $LASTEXITCODE
            if (!(Test-SkillMirror $from $to)) {
                throw "Failed to publish $path (robocopy $code). $($log -join ' ')"
            }
            if ($code -ge 8) { Write-Warning "Verified $path byte-for-byte after robocopy $code. $($log -join ' ')" }
        }
        $guide = Join-Path $editor 'AGENTS.md'
        if (!(Test-Path -LiteralPath $guide)) {
            $links = foreach ($name in $skills) { "- [$name](.agents/skills/$name/SKILL.md)" }
            [IO.File]::WriteAllLines($guide, [string[]](@('# GameEditor', '') + $links))
        }
        [IO.File]::WriteAllText($stamp, "$revision`n")
    } finally {
        $lock.Dispose()
    }
} finally {
    if ([IO.Path]::GetDirectoryName($scratch) -eq [IO.Path]::GetTempPath().TrimEnd('\', '/')) {
        Remove-Item -LiteralPath $scratch -Recurse -Force
    }
}
Write-Output "Published DeepCore skills $revision to $editor"
