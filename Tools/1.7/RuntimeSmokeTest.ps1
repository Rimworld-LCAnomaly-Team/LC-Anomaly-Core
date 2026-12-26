param(
    [string]$RimWorldRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..\..\..')).Path,
    [ValidateSet('English', 'ChineseSimplified')][string]$Language = 'English',
    [ValidateSet('WithoutAnomaly', 'All', 'BaseGame')][string]$DlcProfile = 'WithoutAnomaly',
    [ValidateSet('Family','Release','Signals','Advent','AdventRecovery','AdventLive','AdventAftercare','Starter','Training','Gifts','Contact','Duel','Continuity','Stress','Races','Ancot','Miho','Monolyn')][string]$Suite = 'Family',
    [switch]$StartupOnly,
    [string]$LoadSave,
    [int]$TimeoutSeconds = 180,
    [switch]$WithEBF
)

$ErrorActionPreference = 'Stop'
$coreRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$artifactRoot = Join-Path $coreRoot '.runtime-test-1.7'
$testRoot = Join-Path $artifactRoot "$DlcProfile-$Language"
if ($Suite -ne 'Family') { $testRoot = Join-Path $artifactRoot "$Suite-$DlcProfile-$Language" }
if ($WithEBF) { $testRoot += '-EBF' }
if ($LoadSave) {
    if ($StartupOnly) { throw 'LoadSave and StartupOnly are mutually exclusive.' }
    $testRoot += '-Imported'
    New-Item -ItemType Directory -Path (Join-Path $testRoot 'Saves') -Force | Out-Null
    Copy-Item -LiteralPath $LoadSave -Destination (Join-Path $testRoot 'Saves/LC17_Validation.rws') -Force
}
$injectedDll = Join-Path $coreRoot '1.7\Assemblies\RuntimeValidation.dll'
if (Test-Path -LiteralPath $injectedDll) { throw "Validation assembly already present: $injectedDll" }
$harnessProject = Join-Path $PSScriptRoot 'RuntimeValidation\RuntimeValidation.csproj'
& dotnet build $harnessProject -c Release --nologo -v:q "/p:RimWorldRoot=$RimWorldRoot"
if ($LASTEXITCODE -ne 0) { throw 'Runtime validation harness failed to build.' }
New-Item -ItemType Directory -Path (Join-Path $testRoot 'Config') -Force | Out-Null
$ids = @(
    'brrainz.harmony', 'ludeon.rimworld', 'ludeon.rimworld.royalty', 'ludeon.rimworld.ideology',
    'ludeon.rimworld.biotech', 'ludeon.rimworld.anomaly', 'ludeon.rimworld.odyssey',
    'erdelf.humanoidalienraces', 'vanillaexpanded.backgrounds',
    'darthcy.lc.anomalycore', 'darthcy.lc.abnormalities', 'darthcy.lc.anomalystory', 'darthcy.lc.anomalyordeals',
    'darthcy.lc.har.patch',
    'darthcy.lc.anomalybackgrounds', 'lcanomaly.animationstudio'
)
if ($DlcProfile -eq 'WithoutAnomaly') { $ids = @($ids | Where-Object { $_ -ne 'ludeon.rimworld.anomaly' }) }
if ($DlcProfile -eq 'BaseGame') { $ids = @($ids | Where-Object { $_ -notlike 'ludeon.rimworld.*' }) }
if ($Suite -ne 'Family') {
    $ids = @($ids | Where-Object { $_ -eq 'brrainz.harmony' -or $_ -like 'ludeon.*' })
    $raceTest = $Suite -in 'Races','Ancot','Monolyn','Miho'
    if ($raceTest) {
        $ids += 'erdelf.humanoidalienraces'
        if ($Suite -in 'Races','Ancot') { $ids += 'ancot.ancotlibrary','ancot.kiirorace','ancot.milirarace' }
        if ($Suite -in 'Races','Monolyn') { $ids += 'asel.monolynrace' }
        if ($Suite -in 'Races','Miho') { $ids += 'miho.fortifiedoutremer' }
    }
    $ids += 'darthcy.lc.anomalycore','darthcy.lc.abnormalities'
    if ($raceTest) { $ids += 'darthcy.lc.har.patch' }
}
if ($WithEBF) {
    $index = $ids.IndexOf('darthcy.lc.anomalycore')
    $ids = $ids[0..($index-1)] + 'v1024.ebframework' + $ids[$index..($ids.Count-1)]
}
$gameVersion = ((Get-Content -LiteralPath (Join-Path $RimWorldRoot 'Version.txt') -TotalCount 1) -split '\s+')[0]
$config = "<ModsConfigData><version>$gameVersion</version><activeMods>" +
    (($ids | ForEach-Object { "<li>$_</li>" }) -join '') + '</activeMods><knownExpansions>' +
    ((@('ludeon.rimworld', 'ludeon.rimworld.royalty', 'ludeon.rimworld.ideology', 'ludeon.rimworld.biotech',
        'ludeon.rimworld.anomaly', 'ludeon.rimworld.odyssey') | ForEach-Object { "<li>$_</li>" }) -join '') +
    '</knownExpansions></ModsConfigData>'
[IO.File]::WriteAllText((Join-Path $testRoot 'Config\ModsConfig.xml'), $config)
$prefsPath = Join-Path $testRoot 'Config\Prefs.xml'
$prefs = [xml]::new()
if (Test-Path -LiteralPath $prefsPath) { $prefs.Load($prefsPath) }
else { $prefs.LoadXml('<PrefsData />') }
$languageNode = $prefs.SelectSingleNode('/PrefsData/langFolderName')
if (-not $languageNode) {
    $languageNode = $prefs.CreateElement('langFolderName')
    $prefs.DocumentElement.AppendChild($languageNode) | Out-Null
}
$languageNode.InnerText = if ($Language -eq 'ChineseSimplified') { 'ChineseSimplified (简体中文)' } else { $Language }
# RimWorld 1.7.5014 Waylith pauses hidden windows unless runInBackground is true.
$runInBgNode = $prefs.SelectSingleNode('/PrefsData/runInBackground')
if (-not $runInBgNode) {
    $runInBgNode = $prefs.CreateElement('runInBackground')
    $prefs.DocumentElement.AppendChild($runInBgNode) | Out-Null
}
$runInBgNode.InnerText = 'True'
# The hidden full-screen Waylith swap chain can stop presenting UI frames while the
# simulation still runs. Pin only the isolated profile so Repaint is exercised too.
foreach ($entry in @{fullscreen='False'; screenWidth='1320'; screenHeight='800'}.GetEnumerator()) {
    $node = $prefs.SelectSingleNode('/PrefsData/' + $entry.Key)
    if (-not $node) {
        $node = $prefs.CreateElement($entry.Key)
        $prefs.DocumentElement.AppendChild($node) | Out-Null
    }
    $node.InnerText = $entry.Value
}
$prefs.Save($prefsPath)
$previousEnabled = $env:LC17_RUNTIME_TEST
$previousMode = $env:LC17_TEST_MODE
$previousProfile = $env:LC17_DLC_PROFILE
$previousSuite = $env:LC17_TEST_SUITE
$process = $null
try {
    Copy-Item -LiteralPath (Join-Path $artifactRoot 'Harness\RuntimeValidation.dll') -Destination $injectedDll -Force
    $env:LC17_RUNTIME_TEST = '1'
    $env:LC17_DLC_PROFILE = $DlcProfile
    $env:LC17_TEST_SUITE = $Suite
    $stages = if ($StartupOnly) { @('startup') } elseif ($LoadSave) { @('load') } else { @('map', 'load') }
    $diagnostics = @()
    foreach ($stage in $stages) {
        $env:LC17_TEST_MODE = $stage
        $log = Join-Path $testRoot "$Language-$stage.log"
        $stderr = Join-Path $testRoot "$Language-$stage-stderr.log"
        $process = Start-Process -FilePath (Join-Path $RimWorldRoot 'RimWorld.exe') -WorkingDirectory $RimWorldRoot `
            -ArgumentList ('-savedatafolder="' + $testRoot + '"') -WindowStyle Hidden -PassThru `
            -RedirectStandardOutput $log -RedirectStandardError $stderr
        $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
        $marker = if ($stage -eq 'startup') { '[LC17 Validation] Def validation complete.' } elseif ($stage -eq 'map') { '[LC17 Validation] MAP PASS;' } else { '[LC17 Validation] SAVE LOAD PASS;' }
        $finished = $false
        while ((Get-Date) -lt $deadline) {
            Start-Sleep -Seconds 2
            $content = if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Raw -ErrorAction SilentlyContinue } else { '' }
            if ($null -eq $content) { $content = '' }
            if ($content.Contains($marker)) { $finished = $true; break }
            if ($content.Contains('[LC17 Validation] Startup failed:')) { break }
            if ($content.Contains('[LC17 Validation] Map test failed:')) { break }
            $process.Refresh()
            if ($process.HasExited) { break }
        }
        if (-not $process.HasExited) { Stop-Process -Id $process.Id -Force; $process.WaitForExit() }
        $process = $null
        if (-not $finished) { throw "Runtime stage '$stage' failed or timed out; inspect $log" }
        if ($WithEBF -and $Suite -eq 'Release' -and $stage -eq 'map' -and
            -not $content.Contains('[LC17] PALE passed: EBF=True')) {
            throw "EBF health adjustment was not exercised; inspect $log"
        }
        # The quick-test scenario can log this base-game initialization warning.
        # VBE's optional VELogo is also absent in the installed third-party package.
        $errors = Get-Content -LiteralPath $log | Where-Object {
            $_ -match '^\d\d:\d\d:\d\d\s+ERROR ' -and
            $_ -notmatch "Accessing TicksAbs but gameStartAbsTick is not set|Could not load Texture2D at 'UI/VELogo'"
        }
        $translationErrors = Select-String -LiteralPath $log -Pattern 'Translation data.*errors|Could not resolve cross-reference|Failed to find.*[Tt]ype'
        # 原版在未启用不同 DLC 时的简中报告不同，必须按档位逐条核对。
        if ($Language -eq 'ChineseSimplified' -and $DlcProfile -ne 'All' -and
            @($translationErrors).Count -eq 1 -and $translationErrors.Line -match 'has (\d+) errors') {
            $reportedCount = [int]$Matches[1]
            $expected = Get-Content -LiteralPath (Join-Path $PSScriptRoot "RuntimeValidation\Vanilla17Chinese$DlcProfile.errors.txt")
            $actual = @(Get-Content -LiteralPath (Join-Path $testRoot 'translation-errors.txt') |
                Where-Object { $_.Trim() -ne '' -and $_ -notmatch '^==========' })
            if ($reportedCount -eq $expected.Count -and $actual.Count -eq $expected.Count -and
                -not (Compare-Object $expected $actual -CaseSensitive)) {
                $translationErrors = @()
                Write-Host "Matched $reportedCount verified vanilla 1.7 Chinese translation diagnostics for $DlcProfile."
            }
        }
        if ($errors -or $translationErrors) {
            # 即使种族上游有翻译或交叉引用错误，也收集读档证据。整套仍报告失败。
            $diagnostics += @($errors) + @($translationErrors.Line)
            Write-Warning "$Language $stage completed with diagnostics; log: $log"
            continue
        }
        Write-Host "$Language $stage passed; log: $log"
    }
    if ($diagnostics.Count -gt 0) { throw "Runtime validation failed:`n$($diagnostics -join "`n")" }
}
finally {
    if ($process -and -not $process.HasExited) { Stop-Process -Id $process.Id -Force; $process.WaitForExit() }
    if (Test-Path -LiteralPath $injectedDll) { Remove-Item -LiteralPath $injectedDll }
    $env:LC17_RUNTIME_TEST = $previousEnabled
    $env:LC17_TEST_MODE = $previousMode
    $env:LC17_DLC_PROFILE = $previousProfile
    $env:LC17_TEST_SUITE = $previousSuite
}
