param([Parameter(Mandatory)][string]$EditorRoot)

$ErrorActionPreference = 'Stop'
$editor = [IO.Path]::GetFullPath($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($EditorRoot))
$canonical = (Resolve-Path -LiteralPath $PSScriptRoot).ProviderPath
if ($editor.TrimEnd('\', '/') -eq $canonical) {
    throw 'Choose an editor package directory distinct from the DeepCore checkout.'
}

$skills = @('deepcore-fullstack', 'deepcore-battle-authoring', 'deepcore-battle-extension', 'deepeditor-content-workflow', 'deepeditor-project-integration')
$index = Join-Path $canonical '.agents/deepcore-snapshot'
$offline = (Test-Path -LiteralPath $index -PathType Leaf) -and !(Test-Path -LiteralPath (Join-Path $canonical '.git'))
if ($offline) {
    $items = Get-Content -LiteralPath $index -Encoding UTF8
    if ($items[0] -notmatch '^[a-f0-9]{64}$') { throw 'Invalid DeepCore snapshot index.' }
    $revision = 'snapshot-' + $items[0]
    $guideAtRevision = Get-Content -LiteralPath (Join-Path $canonical 'AGENTS.md') -Encoding UTF8
} else {
    $revision = git -C $canonical rev-parse --verify HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Cannot resolve the DeepCore revision.' }
    $guideAtRevision = git -C $canonical show "${revision}:AGENTS.md"
    if ($LASTEXITCODE -ne 0) { throw "Cannot read the public skill index at $revision." }
}
if ($guideAtRevision -match '\.agents/skills/deepcore-framework-guide/SKILL\.md') {
    $skills += 'deepcore-framework-guide'
}
$paths = foreach ($name in $skills) { ".agents/skills/$name" }
$agents = Join-Path $editor '.agents'
$published = Join-Path $agents 'skills'
$scratch = Join-Path ([IO.Path]::GetTempPath()) ('deepcore-export-' + [guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($scratch) | Out-Null
try {
    $snapshot = Join-Path $scratch 'snapshot'
    if ($offline) {
        foreach ($item in @('AGENTS.md') + @($items | Select-Object -Skip 1)) {
            if ($item -ne 'AGENTS.md' -and ($item -notmatch '^\.agents/skills/(deepcore-|deepeditor-)' -or
                $item -match '(^|/)\.\.(/|$)|[:\\]')) { throw "Invalid skill entry $item." }
            if ($item -ne 'AGENTS.md' -and ($item.Split('/')[2] -notin $skills)) { continue }
            $destination = Join-Path $snapshot $item
            [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination)) | Out-Null
            [IO.File]::Copy((Join-Path $canonical $item), $destination)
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
        # Retire only a previously published mirror, never a linked directory.
        if (Test-Path -LiteralPath $legacy) {
            if (!(Test-Path -LiteralPath $stamp -PathType Leaf) -or
                !(Test-Path -LiteralPath (Join-Path $legacy 'SKILL.md') -PathType Leaf) -or
                (Get-ChildItem -LiteralPath $legacy -Force -Recurse -Attributes ReparsePoint)) {
                throw "Review unmanaged or linked skill directory before export: $legacy"
            }
            Remove-Item -LiteralPath $legacy -Recurse -Force
        }
        [IO.File]::Delete($stamp)
        foreach ($path in $paths) {
            robocopy (Join-Path $snapshot $path) (Join-Path $editor $path) /MIR /IS /IT /IM /XJ /R:1 /W:1 /NFL /NDL /NJH /NJS /NP | Out-Null
            if ($LASTEXITCODE -ge 8) { throw "Failed to publish $path (robocopy $LASTEXITCODE)." }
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
