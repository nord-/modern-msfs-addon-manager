# Prints the version of the next release from the commits since the last v* tag, or nothing when they call for none.
# feat! or a BREAKING CHANGE footer raises major (minor before 1.0), feat raises minor, fix, perf and revert raise patch.
# A "Release-As: 1.0.0" footer names the version itself; it must be higher than the last one.
param([switch]$Test)
$ErrorActionPreference = 'Stop'

function Get-NextVersion([string]$LastTag, [string[]]$Messages) {
    $level = 0
    # The newest commit comes first.
    foreach ($message in $Messages) {
        if ($message -match '(?m)^Release-As: (\d+\.\d+\.\d+)\s*$') {
            $named = $Matches[1]
            if ($LastTag -and [version]$named -le [version]$LastTag.TrimStart('v')) { throw "Release-As: $named is not higher than $LastTag." }
            return $named
        }
    }

    foreach ($message in $Messages) {
        if ($message -match '\A\w+(\([^)]*\))?!:' -or $message -cmatch '(?m)^BREAKING[ -]CHANGE:') { $level = 3 }
        elseif ($message -match '\Afeat(\([^)]*\))?:') { $level = [Math]::Max($level, 2) }
        elseif ($message -match '\A((fix|perf|revert)(\([^)]*\))?:|Revert ")') { $level = [Math]::Max($level, 1) }
    }

    if ($level -eq 0) { return }
    if (-not $LastTag) { return '0.1.0' }

    $v = [version]$LastTag.TrimStart('v')
    if ($level -eq 3 -and $v.Major -eq 0) { $level = 2 }
    switch ($level) {
        3 { "$($v.Major + 1).0.0" }
        2 { "$($v.Major).$($v.Minor + 1).0" }
        1 { "$($v.Major).$($v.Minor).$($v.Build + 1)" }
    }
}

if ($Test) {
    $cases = @(
        @($null, @('docs: a'), $null),
        @($null, @('fix: a'), '0.1.0'),
        @('v0.1.0', @('chore: a', 'style: b', 'docs: mentions feat: x'), $null),
        @('v0.1.0', @('fix(ui): a', 'docs: b'), '0.1.1'),
        @('v0.1.9', @('fix: a', 'feat: b', 'perf: c'), '0.2.0'),
        @('v0.2.3', @('feat!: a'), '0.3.0'),
        @('v1.2.3', @("fix: a`n`nBREAKING CHANGE: b"), '2.0.0'),
        @('v1.2.3', @('feat(x): a'), '1.3.0'),
        @('v0.1.0', @('revert: a'), '0.1.1'),
        @('v0.1.0', @('Revert "feat: a"'), '0.1.1'),
        @('v0.3.0', @('feat: a', "ci: b`n`nText.`n`nRelease-As: 1.0.0`n"), '1.0.0'),
        @('v1.0.0', @('fix: mentions Release-As: 2.0.0'), '1.0.1')
    )
    foreach ($case in $cases) {
        $got = Get-NextVersion $case[0] $case[1]
        if ($got -ne $case[2]) { throw "$($case[0]) + $($case[1] -join ' | '): expected '$($case[2])', got '$got'" }
    }

    Write-Host "$($cases.Count) cases passed"
    return
}

# A re-run of an older run: its commit is already in a release.
if (git tag --contains HEAD --list 'v*') { return }

$last = @(git tag --merged HEAD --list 'v*' --sort=-v:refname)[0]
$range = if ($last) { "$last..HEAD" } else { 'HEAD' }
# %x01 separates the commits, since a message holds newlines.
$log = (git log --format='%x01%B' $range) -join "`n"
if ($LASTEXITCODE) { throw 'git log failed.' }
Get-NextVersion $last @($log -split "`u{1}" | Where-Object { $_ })
