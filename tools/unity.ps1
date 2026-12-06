#requires -Version 7.2
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
[System.Globalization.CultureInfo]::CurrentCulture = [System.Globalization.CultureInfo]::InvariantCulture

$ProjectRoot = Split-Path $PSScriptRoot -Parent
$DescriptorPath = Join-Path $ProjectRoot 'Library/Pipeline/.unity-pipeline-port'
$ConsoleCursorPath = Join-Path $ProjectRoot 'Temp/unity-ps-console-cursor.json'
$MaxUnreachableSeconds = 180
$DeletedQtnPattern = 'No importer for .+\.qtn'
$PipelineFramePattern = '^(Unity\.Pipeline\.|System\.Runtime\.CompilerServices\.AsyncTaskMethodBuilder|System\.Reflection\.MethodBase:Invoke|UnityEditor\.EditorApplication:Internal_CallUpdateFunctions|Script:<(Initialize|Factory)>)'
$CompileErrorPattern ='^(?<file>.+?)\((?<line>\d+),(?<col>\d+)\): error (?<code>\w+): (?<msg>.*)$'

$ExitOk = 0
$ExitFailed = 1
$ExitUsage = 2
$ExitUnreachable = 3
$ExitDialog = 4

$HelpText = @'
pwsh tools/unity.ps1 <command> [args]     exit: 0 ok, 1 failed, 2 usage, 3 timeout/unreachable, 4 modal dialog
  status [-Json]                           editor state: status, compiling, playMode, codeLoadCount, dialog
  refresh [-Timeout 300]                   run after every batch of edits: import, qtn codegen (also re-run when a .qtn was
                                           deleted), compile, domain reload; prints compile errors as file:line:col and errors
                                           logged meanwhile; exit 1 if any. Refused in Play mode
  console [-Level log|warn|error] [-Tail 30] [-New] [-Stack] [-Clear]
                                           console entries; -New = only entries since the previous console call; -Clear empties it
  test [filter] [-By TestName|Assembly|Category] [-NoRefresh] [-Timeout 600]
                                           refresh, then Edit Mode tests (filter = partial name); prints counts and failures
                                           with stack traces; exit 1 on failure, 2 when nothing matched
  play [-Scene Assets/x.unity] [-Save|-Discard] [-Timeout 120]
                                           enter Play mode, wait until frames tick; prints errors logged on start. -Scene is
                                           skipped when it is already the open scene; Quantum's auto-bake on Play marks it dirty
  stop [-Timeout 120]                      leave Play mode and wait until the editor is idle
  screenshot <path.png> [-Width 1280] [-Height 720] [-Camera name]
                                           save the Game view; relative paths resolve against the project root (use Temp/)
  eval "<C# code>" | eval -File x.cs [-Timeout 30] [-Json]
                                           run C# in the editor: 'return x;' or a trailing expression is the result;
                                           'await Wait.Until(() => cond, 10000);' waits across frames
  dialog [-Press <button>]                 list modal dialogs blocking the editor; -Press clicks a button by its label.
                                           Every command exits 4 and lists the dialog when one blocks it
  build [-Development] [-Timeout 1800]     refresh, then build the Windows 64-bit player into build/<productName>.exe from the
                                           enabled scenes in ProjectSettings/EditorBuildSettings.asset; waits for the build and
                                           prints the result, output path, size, time and build errors; exit 1 on failure.
                                           Refused in Play mode; the editor is busy for the whole build
  cmd <group> <name> [--arg value ...]     run any pipeline command, prints the JSON reply (escape hatch)
  help                                     this text
'@

function Write-Line([string]$Text) { [Console]::Out.WriteLine($Text) }

function Exit-With([string]$Message, [int]$Code) {
    if ($Message) { Write-Line $Message }
    exit $Code
}

function Read-Descriptor {
    if (-not (Test-Path -LiteralPath $DescriptorPath)) { return $null }
    try { $descriptor = Get-Content -LiteralPath $DescriptorPath -Raw | ConvertFrom-Json } catch { return $null }
    if (-not $descriptor.port -or -not $descriptor.evalToken) { return $null }
    $descriptor
}

function Get-HttpClient {
    if (-not $script:HttpClient) {
        $handler = [System.Net.Http.SocketsHttpHandler]::new()
        $handler.UseProxy = $false
        $script:HttpClient = [System.Net.Http.HttpClient]::new($handler)
        $script:HttpClient.Timeout = [System.Threading.Timeout]::InfiniteTimeSpan
    }
    $script:HttpClient
}

function Get-NativeDialogs([int]$UnityPid) {
    try {
        if (-not $script:UiAutomationLoaded) {
            Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
            $script:UiAutomationLoaded = $true
        }
        $element = [System.Windows.Automation.AutomationElement]
        $children = [System.Windows.Automation.TreeScope]::Children
        $descendants = [System.Windows.Automation.TreeScope]::Descendants
        $ofUnity = [System.Windows.Automation.PropertyCondition]::new($element::ProcessIdProperty, $UnityPid)
        $isDialog = [System.Windows.Automation.PropertyCondition]::new($element::ClassNameProperty, '#32770')
        $windows = @()
        foreach ($window in $element::RootElement.FindAll($children, $ofUnity)) {
            if ($window.Current.ClassName -eq '#32770') { $windows += $window }
            $windows += @($window.FindAll($children, $isDialog))
        }
        foreach ($window in $windows) {
            $controls = @($window.FindAll($descendants, [System.Windows.Automation.Condition]::TrueCondition))
            $buttons = @($controls | Where-Object { $_.Current.ClassName -eq 'Button' -or $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::Button })
            $texts = @($controls | Where-Object { $_.Current.ClassName -in 'Static', 'Edit' -or $_.Current.ControlType -eq [System.Windows.Automation.ControlType]::Text })
            [pscustomobject]@{
                title          = $window.Current.Name
                message        = (@($texts | ForEach-Object { $_.Current.Name } | Where-Object { $_ }) -join ' ')
                buttons        = @($buttons | ForEach-Object { $_.Current.Name -replace '&', '' } | Where-Object { $_ -and $_ -ne 'Close' })
                buttonElements = $buttons
            }
        }
    } catch {
        @()
    }
}

function Send-Request([string]$Method, [string]$Path, $Body, [double]$TimeoutSec, [switch]$IgnoreDialogs) {
    $descriptor = Read-Descriptor
    if (-not $descriptor) { return [pscustomobject]@{ Reachable = $false; Delivered = $false; Reason = 'descriptor missing' } }
    $request = [System.Net.Http.HttpRequestMessage]::new([System.Net.Http.HttpMethod]::new($Method), "http://127.0.0.1:$($descriptor.port)$Path")
    $request.Headers.Authorization = [System.Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer', $descriptor.evalToken)
    if ($null -ne $Body) {
        $request.Content = [System.Net.Http.StringContent]::new(($Body | ConvertTo-Json -Depth 20 -Compress), [System.Text.Encoding]::UTF8, 'application/json')
    }
    $cancellation = [System.Threading.CancellationTokenSource]::new([TimeSpan]::FromSeconds([Math]::Max(1, $TimeoutSec)))
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    $nextDialogScan = 3
    try {
        $task = (Get-HttpClient).SendAsync($request, $cancellation.Token)
        while (-not $task.Wait(500)) {
            if (-not $IgnoreDialogs -and $clock.Elapsed.TotalSeconds -ge $nextDialogScan) {
                $nextDialogScan = $clock.Elapsed.TotalSeconds + 3
                $dialogs = @(Get-NativeDialogs $descriptor.pid)
                if ($dialogs.Count -gt 0) { Exit-Dialog $dialogs }
            }
        }
        $response = $task.Result
        $content = $response.Content.ReadAsStringAsync().GetAwaiter().GetResult()
    } catch {
        $reason = $_.Exception.GetBaseException().Message
        return [pscustomobject]@{ Reachable = $false; Delivered = $cancellation.IsCancellationRequested; Reason = $reason }
    }
    if ([int]$response.StatusCode -eq 401) { return [pscustomobject]@{ Reachable = $false; Delivered = $false; Reason = 'token rejected' } }
    $data = $null
    if ($content) { try { $data = $content | ConvertFrom-Json -Depth 64 } catch { $data = $content } }
    [pscustomobject]@{ Reachable = $true; Delivered = $true; Code = [int]$response.StatusCode; Data = $data }
}

function Show-Dialogs($Dialogs) {
    foreach ($dialog in @($Dialogs)) {
        if (-not $dialog) { continue }
        Write-Line ("dialog: ""{0}"" | {1} | buttons: {2}" -f $dialog.title, ($dialog.message -replace '\s+', ' '), (@($dialog.buttons) -join ', '))
    }
}

function Exit-Dialog($Dialogs) {
    Show-Dialogs $Dialogs
    Exit-With "error: a modal dialog blocks the editor. Run 'dialog -Press <button>' or ask a human to close it." $ExitDialog
}

function Invoke-Api([string]$Method, [string]$Path, $Body, [datetime]$Deadline, [switch]$NoRetryAfterDelivery, [switch]$IgnoreDialogs) {
    $unreachableSince = $null
    while ($true) {
        $remaining = ($Deadline - [datetime]::UtcNow).TotalSeconds
        $requestTimeout = if ($Method -eq 'GET') { 15 } else { [Math]::Max(5, $remaining + 5) }
        $response = Send-Request $Method $Path $Body $requestTimeout -IgnoreDialogs:$IgnoreDialogs
        if ($response.Reachable) {
            $data = $response.Data
            if ($response.Code -eq 503 -and $data.busyReason -eq 'blocked_by_dialog') { Exit-Dialog $data.dialogs }
            if (-not ($response.Code -eq 503 -and $data.retryable)) { return $response }
        } elseif ($response.Delivered -and $NoRetryAfterDelivery) {
            Exit-With "error: no reply from the editor within the timeout ($($response.Reason))" $ExitUnreachable
        } else {
            if (-not $unreachableSince) { $unreachableSince = [datetime]::UtcNow }
            if (([datetime]::UtcNow - $unreachableSince).TotalSeconds -gt $MaxUnreachableSeconds) {
                Exit-With "error: editor unreachable for $MaxUnreachableSeconds s ($($response.Reason)). Is Unity running with the pipeline server?" $ExitUnreachable
            }
        }
        if ([datetime]::UtcNow -gt $Deadline) {
            $why = if ($response.Reachable) { "editor busy: $($response.Data.busyReason)" } else { "unreachable: $($response.Reason)" }
            Exit-With "error: timed out ($why)" $ExitUnreachable
        }
        Start-Sleep -Milliseconds 400
    }
}

function New-Deadline([double]$Seconds) { [datetime]::UtcNow.AddSeconds($Seconds) }

function Invoke-UnityCommand([string]$Name, [hashtable]$Parameters = @{}, [datetime]$Deadline = (New-Deadline 60), [switch]$IgnoreDialogs) {
    $timeoutMs = [int][Math]::Max(1000, ($Deadline - [datetime]::UtcNow).TotalMilliseconds)
    $body = @{ command = $Name; parameters = $Parameters; timeout = $timeoutMs }
    (Invoke-Api 'POST' '/api/exec' $body $Deadline -NoRetryAfterDelivery -IgnoreDialogs:$IgnoreDialogs).Data
}

function Get-EditorStatus([datetime]$Deadline = (New-Deadline 30)) {
    (Invoke-Api 'GET' '/api/editor_status' $null $Deadline).Data
}

function Wait-EditorIdle([datetime]$Deadline) {
    while ($true) {
        $status = Get-EditorStatus $Deadline
        if ($status.status -eq 'blocked_by_dialog') { Exit-Dialog $status.dialog }
        if (-not $status.compiling -and -not $status.domainReloadInProgress -and $status.status -in 'ready', 'playing') { return $status }
        if ([datetime]::UtcNow -gt $Deadline) { Exit-With "error: timed out waiting for the editor to go idle (status $($status.status))" $ExitUnreachable }
        Start-Sleep -Milliseconds 300
    }
}

function Get-ErrorText($Reply) {
    $text = @($Reply.error, $Reply.errorDetails) | Where-Object { $_ } | Select-Object -Unique
    ($text -join ': ').Trim()
}

function Remove-RichText([string]$Text) { $Text -replace '</?(color|b|i|size)(=[^>]*)?>', '' }

function Format-CompileError([string]$Message) {
    $match = [regex]::Match($Message.Trim(), $CompileErrorPattern)
    if (-not $match.Success) { return $Message.Trim() }
    '{0}:{1}:{2}: {3}: {4}' -f ($match.Groups['file'].Value -replace '\\', '/'),$match.Groups['line'].Value, $match.Groups['col'].Value, $match.Groups['code'].Value, $match.Groups['msg'].Value
}

function Get-SourceLocation([string]$StackTrace) {
    $frames = [regex]::Matches($StackTrace, '\(at (?<path>[^)]+?):(?<line>\d+)\)')
    $projectFrame = $frames | Where-Object { $_.Groups['path'].Value -like 'Assets/*' } | Select-Object -First 1
    if ($projectFrame) { return "$($projectFrame.Groups['path'].Value):$($projectFrame.Groups['line'].Value)" }
    $null
}

function Format-ConsoleEntry($Entry, [switch]$WithStack) {
    $tag = switch ($Entry.level) { 'error' { 'E' } 'warn' { 'W' } default { 'I' } }
    $time = ([datetime]$Entry.timestampUtc).ToLocalTime().ToString('HH:mm:ss')
    $message = (Remove-RichText $Entry.message).TrimEnd()
    $lines = @($message -split "`r?`n")
    $line = "[$tag] $time $($lines[0])"
    if ($Entry.level -ne 'log' -and $Entry.stackTrace -and -not $WithStack) {
        $location = Get-SourceLocation $Entry.stackTrace
        if ($location) { $line += "  @ $location" }
    }
    $output = @($line)
    if ($lines.Count -gt 1) { $output += $lines[1..($lines.Count - 1)] | Where-Object { $_.Trim() } | ForEach-Object { "    $_" } }
    if ($WithStack -and $Entry.stackTrace) {
        $output += ($Entry.stackTrace.TrimEnd() -split "`r?`n") | Where-Object { $_ -notmatch $PipelineFramePattern } | ForEach-Object { "    $_" }
    }
    $output
}

function Get-ConsoleCursor([datetime]$Deadline) {
    $reply = Invoke-UnityCommand 'console status' @{} $Deadline
    [pscustomobject]@{ cursor = $reply.result.cursor; session = $reply.result.session }
}

function Get-ConsoleSince($Cursor, [string]$Level, [int]$Tail, [datetime]$Deadline) {
    $parameters = @{ level = $Level; tail = $Tail }
    if ($Cursor) { $parameters.since = $Cursor.cursor; $parameters['since-session'] = $Cursor.session }
    (Invoke-UnityCommand 'console get' $parameters $Deadline).result
}

function Read-Options([string[]]$Arguments, [hashtable]$Spec) {
    $options = [ordered]@{ Positional = [System.Collections.Generic.List[string]]::new() }
    foreach ($name in $Spec.Keys) { $options[$name] = if ($Spec[$name] -eq 'switch') { $false } else { $null } }
    for ($i = 0; $i -lt $Arguments.Count; $i++) {
        $argument = $Arguments[$i]
        if ($argument -match '^-(?<name>[A-Za-z][\w]*)$' -and $Spec.ContainsKey($Matches.name)) {
            $name = ($Spec.Keys | Where-Object { $_ -eq $Matches.name })
            if ($Spec[$name] -eq 'switch') { $options[$name] = $true; continue }
            if ($i + 1 -ge $Arguments.Count) { Exit-With "error: -$name needs a value" $ExitUsage }
            $options[$name] = $Arguments[++$i]
            continue
        }
        if ($argument -match '^-[A-Za-z]') { Exit-With "error: unknown option $argument. Run 'help'." $ExitUsage }
        $options.Positional.Add($argument)
    }
    [pscustomobject]$options
}

function Get-Option($Options, [string]$Name, $Default) {
    $value = $Options.$Name
    if ($null -ne $value) { return $value }
    $Default
}

function Resolve-ProjectPath([string]$Path) {
    if ([System.IO.Path]::IsPathRooted($Path)) { return [System.IO.Path]::GetFullPath($Path) }
    [System.IO.Path]::GetFullPath((Join-Path $ProjectRoot $Path))
}

function Get-CompileErrors($RecompileStatus, [datetime]$Deadline) {
    $errors = @($RecompileStatus.errors | Where-Object { $_ })
    if ($errors.Count -eq 0) {
        $console = Get-ConsoleSince $null 'error' 500 $Deadline
        $errors = @($console.entries | Where-Object { $_.message -match '\(\d+,\d+\): error \w+:' } | ForEach-Object { $_.message })
    }
    @($errors | ForEach-Object { Format-CompileError $_ } | Select-Object -Unique)
}

function Wait-RecompileFinished([datetime]$Deadline) {
    while ($true) {
        $status = (Invoke-UnityCommand 'script recompile_status' @{} $Deadline).result
        if ($status.status -in 'completed', 'up_to_date', 'idle') { return $status }
        if ([datetime]::UtcNow -gt $Deadline) { Exit-With "error: timed out waiting for compilation (status $($status.status))" $ExitUnreachable }
        Start-Sleep -Milliseconds 400
    }
}

function Wait-DomainReload([int]$PreviousCodeLoadCount, [datetime]$Deadline) {
    $idleWithoutReloadSince = $null
    while ($true) {
        $status = Wait-EditorIdle $Deadline
        if ($status.codeLoadCount -gt $PreviousCodeLoadCount) { return $status }
        if (-not $idleWithoutReloadSince) { $idleWithoutReloadSince = [datetime]::UtcNow }
        if (([datetime]::UtcNow - $idleWithoutReloadSince).TotalSeconds -gt 10) { return $status }
        Start-Sleep -Milliseconds 300
    }
}

function Invoke-CompilePasses($Status, [datetime]$Deadline) {
    $compiles = 0
    for ($pass = 1; $pass -le 4; $pass++) {
        $reply = Invoke-UnityCommand 'script recompile' @{} $Deadline
        $state = $reply.result.status
        if ($state -eq 'compiling') {
            $compiles++
            $finished = Wait-RecompileFinished $Deadline
            if ($finished.failed) {
                Wait-EditorIdle $Deadline | Out-Null
                return [pscustomobject]@{ Compiles = $compiles; Errors = @(Get-CompileErrors $finished $Deadline) }
            }
            $Status = Wait-DomainReload $Status.codeLoadCount $Deadline
            continue
        }
        if ($state -eq 'failed') {
            $finished = (Invoke-UnityCommand 'script recompile_status' @{} $Deadline).result
            $errors = @(Get-CompileErrors $finished $Deadline)
            if ($errors.Count -eq 0) { $errors = @('compile failed; no error text found, run: console -Level error') }
            return [pscustomobject]@{ Compiles = $compiles; Errors = $errors }
        }
        if ($state -eq 'up_to_date') { break }
        Exit-With "error: script recompile replied: $(Get-ErrorText $reply)" $ExitFailed
    }
    [pscustomobject]@{ Compiles = $compiles; Errors = @() }
}

function Invoke-Refresh([double]$TimeoutSec) {
    $deadline = New-Deadline $TimeoutSec
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    $status = Wait-EditorIdle $deadline
    if ($status.playMode -ne 'stopped') { Exit-With "error: the editor is in Play mode; run 'stop' first" $ExitUsage }
    $consoleStart = Get-ConsoleCursor $deadline
    $compile = Invoke-CompilePasses $status $deadline
    $compiles = $compile.Compiles

    $logged = Get-ConsoleSince $consoleStart 'warn' 200 $deadline
    $deletedQtnErrors = @($logged.entries | Where-Object { $_.level -eq 'error' -and $_.message -match $DeletedQtnPattern })
    $codegenNote = ''
    if ($deletedQtnErrors.Count -gt 0) {
        $beforeCodegen = Wait-EditorIdle $deadline
        $codegen = Invoke-UnityCommand 'script eval' @{ code = 'Quantum.Editor.QuantumCodeGenQtn.Run(); return null;'; timeout = 120 } $deadline
        if (-not $codegen.success) { Exit-With "error: Qtn codegen after a .qtn deletion failed: $(Get-ErrorText $codegen)" $ExitFailed }
        $afterCodegen = Wait-DomainReload $beforeCodegen.codeLoadCount $deadline
        if ($afterCodegen.codeLoadCount -gt $beforeCodegen.codeLoadCount) { $compiles++ }
        $compile = Invoke-CompilePasses $afterCodegen $deadline
        $compiles += $compile.Compiles
        $codegenNote = ', qtn codegen re-run for deleted .qtn'
        $logged = Get-ConsoleSince $consoleStart 'warn' 200 $deadline
    }
    $compileErrors = $compile.Errors
    $loggedErrors = @($logged.entries | Where-Object { $_.level -eq 'error' -and $_.message -notmatch '\(\d+,\d+\): error \w+:' -and $_.message -notmatch $DeletedQtnPattern })
    $loggedWarnings = @($logged.entries | Where-Object { $_.level -eq 'warn' -and $_.message -notmatch '\(\d+,\d+\): warning \w+:' })
    $seconds = '{0:0.0}s' -f $clock.Elapsed.TotalSeconds
    $what = if ($compiles -gt 0) { "compiled x$compiles$codegenNote" } else { "up to date$codegenNote" }

    if ($compileErrors.Count -gt 0) {
        Write-Line "FAILED: $($compileErrors.Count) compile error(s) ($seconds)"
        $compileErrors | ForEach-Object { Write-Line $_ }
    } elseif ($loggedErrors.Count -gt 0) {
        Write-Line "FAILED: $what, but $($loggedErrors.Count) error(s) logged during refresh ($seconds)"
    } else {
        Write-Line "ok: $what, $($loggedWarnings.Count) new warning(s) ($seconds)"
    }
    $loggedErrors | ForEach-Object { Format-ConsoleEntry $_ } | ForEach-Object { Write-Line $_ }
    if ($compileErrors.Count -gt 0 -or $loggedErrors.Count -gt 0) { return $false }
    $true
}

function Invoke-StatusCommand($Options) {
    $status = Get-EditorStatus
    if ($Options.Json) { Write-Line ($status | ConvertTo-Json -Depth 10 -Compress); return }
    $compact = [ordered]@{
        status                 = $status.status
        compiling              = $status.compiling
        domainReloadInProgress = $status.domainReloadInProgress
        playMode               = $status.playMode
        codeLoadCount          = $status.codeLoadCount
        autoRefresh            = $status.autoRefresh
    }
    if ($null -ne $status.frameCount) { $compact.frameCount = $status.frameCount; $compact.playerLoopTicking = $status.playerLoopTicking }
    $failed = (Invoke-UnityCommand 'console status').result.groundTruth.compilationFailed
    $compact.compileErrors = [bool]$failed
    if ($status.dialog) { $compact.dialog = $status.dialog.title }
    Write-Line ($compact | ConvertTo-Json -Compress)
}

function Invoke-ConsoleCommand($Options) {
    $deadline = New-Deadline 30
    $level = Get-Option $Options 'Level' 'log'
    if ($level -eq 'warning') { $level = 'warn' }
    if ($level -notin 'log', 'warn', 'error') { Exit-With 'error: -Level must be log, warn or error' $ExitUsage }
    $tail = [int](Get-Option $Options 'Tail' 30)
    if ($Options.Clear) {
        Invoke-UnityCommand 'console clear' @{} $deadline | Out-Null
        $cursor = Get-ConsoleCursor $deadline
        $cursor | ConvertTo-Json -Compress | Set-Content -LiteralPath $ConsoleCursorPath
        Write-Line 'console cleared'
        return
    }
    $since = $null
    if ($Options.New -and (Test-Path -LiteralPath $ConsoleCursorPath)) {
        $since = Get-Content -LiteralPath $ConsoleCursorPath -Raw | ConvertFrom-Json
    }
    $result = Get-ConsoleSince $since $level $tail $deadline
    [pscustomobject]@{ cursor = $result.cursor; session = $result.session } | ConvertTo-Json -Compress | Set-Content -LiteralPath $ConsoleCursorPath
    $entries = @($result.entries)
    foreach ($entry in $entries) { Format-ConsoleEntry $entry -WithStack:$Options.Stack | ForEach-Object { Write-Line $_ } }
    $counts = $result.counts
    $note = if ($result.reset) { ' (cursor reset: editor restarted, showing tail)' } elseif ($result.dropped) { ' (some entries were cleared or dropped)' } else { '' }
    Write-Line ("-- {0} shown; buffer: {1} errors, {2} warnings, {3} logs{4}" -f $entries.Count, $counts.error, $counts.warn, $counts.log, $note)
}

function Invoke-TestCommand($Options) {
    $timeout = [double](Get-Option $Options 'Timeout' 600)
    if (-not $Options.NoRefresh) {
        if (-not (Invoke-Refresh ([Math]::Min($timeout, 300)))) { exit $ExitFailed }
    }
    $deadline = New-Deadline $timeout
    $parameters = @{ mode = 'editor'; 'async-tests' = $true; timeout = $timeout }
    $filter = $Options.Positional | Select-Object -First 1
    if ($filter) {
        $parameters.filter = $filter
        $parameters['filter-type'] = Get-Option $Options 'By' 'TestName'
    }
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    $reply = Invoke-UnityCommand 'test run' $parameters $deadline
    if (-not $reply.success) { Exit-With "error: $(Get-ErrorText $reply)" $ExitUsage }
    while ($true) {
        Start-Sleep -Milliseconds 500
        $reply = Invoke-UnityCommand 'test status' @{ detail = 'failures' } $deadline
        $run = $reply.result
        if ($run.status -eq 'no_tests' -and $clock.Elapsed.TotalSeconds -lt 10) { continue }
        if ($run.status -notin 'running', 'pending', 'queued') { break }
        if ([datetime]::UtcNow -gt $deadline) {
            Invoke-UnityCommand 'test cancel' | Out-Null
            Exit-With "error: tests timed out after $timeout s and were cancelled" $ExitUnreachable
        }
    }
    $seconds = '{0:0.0}s' -f $clock.Elapsed.TotalSeconds
    if ($run.status -ne 'completed') {
        Exit-With "FAILED: test run $($run.status): $($run.message) $(Get-ErrorText $reply) ($seconds)" $ExitFailed
    }
    $summary = $run.summary
    if ($summary.total -eq 0) { Exit-With "FAILED: no tests matched$(if ($filter) { " '$filter'" }) ($seconds)" $ExitUsage }
    $verdict = if ($summary.failed -gt 0) { 'FAILED' } else { 'ok' }
    Write-Line ("{0}: {1} passed, {2} failed, {3} skipped, {4} inconclusive of {5} ({6}, run {7:0.00}s)" -f $verdict, $summary.passed, $summary.failed, $summary.skipped, $summary.inconclusive, $summary.total, $seconds, $run.duration)
    foreach ($result in @($run.results | Where-Object { $_.status -eq 'Failed' })) {
        Write-Line "--- $($result.fullName)"
        if ($result.message) { ($result.message.TrimEnd() -split "`r?`n") | ForEach-Object { Write-Line "  $_" } }
        if ($result.stackTrace) { ($result.stackTrace.TrimEnd() -split "`r?`n") | ForEach-Object { Write-Line "  $_" } }
    }
    if ($summary.failed -gt 0) { exit $ExitFailed }
}

function Open-SceneForPlay([string]$Scene, $Options, [datetime]$Deadline) {
    $open = Invoke-UnityCommand 'scene list_open' @{} $Deadline
    $targetPath = $Scene -replace '\\', '/'
    if ($targetPath -notmatch '^(Assets|Packages)/') { $targetPath = "Assets/$targetPath" }
    if ($targetPath -notmatch '\.unity$') { $targetPath = "$targetPath.unity" }
    $openScenes = @($open.result)
    if ($openScenes.Count -eq 1 -and $openScenes[0].path -eq $targetPath -and -not $Options.Discard) { return }
    $dirty = @($openScenes | Where-Object { $_.isDirty })
    if ($dirty.Count -gt 0) {
        if ($Options.Save) {
            foreach ($scene in $dirty) {
                $saved = Invoke-UnityCommand 'scene save' @{ path = $scene.path } $Deadline
                if (-not $saved.success) { Exit-With "error: saving $($scene.path) failed: $(Get-ErrorText $saved)" $ExitFailed }
            }
        } elseif ($Options.Discard) {
            $unload = Invoke-UnityCommand 'script eval' @{ code = 'UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene, UnityEditor.SceneManagement.NewSceneMode.Single); return null;' } $Deadline
            if (-not $unload.success) { Exit-With "error: discarding scene changes failed: $(Get-ErrorText $unload)" $ExitFailed }
        } else {
            Exit-With "error: unsaved changes in $(($dirty | ForEach-Object { $_.path }) -join ', '); pass -Save or -Discard" $ExitUsage
        }
    }
    $reply = Invoke-UnityCommand 'scene open' @{ path = $Scene } $Deadline
    if (-not $reply.success) { Exit-With "error: scene open failed: $(Get-ErrorText $reply)" $ExitFailed }
}

function Invoke-PlayCommand($Options) {
    $deadline = New-Deadline ([double](Get-Option $Options 'Timeout' 120))
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    $status = Wait-EditorIdle $deadline
    if ($status.playMode -ne 'stopped') { Exit-With "already in Play mode ($($status.playMode))" $ExitOk }
    if ($Options.Scene) { Open-SceneForPlay $Options.Scene $Options $deadline }
    $consoleStart = Get-ConsoleCursor $deadline
    $reply = Invoke-UnityCommand 'editor.playmode start' @{} $deadline
    if (-not $reply.success) { Exit-With "error: $(Get-ErrorText $reply)" $ExitFailed }
    while ($true) {
        Start-Sleep -Milliseconds 300
        $status = Get-EditorStatus $deadline
        if ($status.status -eq 'blocked_by_dialog') { Exit-Dialog $status.dialog }
        if ($status.playMode -eq 'playing' -and -not $status.domainReloadInProgress -and $status.playerLoopTicking -eq $true) { break }
        if ([datetime]::UtcNow -gt $deadline) { Exit-With "error: timed out entering Play mode (playMode $($status.playMode), ticking $($status.playerLoopTicking))" $ExitUnreachable }
    }
    $scene = (Invoke-UnityCommand 'scene list_open' @{} $deadline).result | Where-Object { $_.isActive } | Select-Object -First 1
    $logged = Get-ConsoleSince $consoleStart 'warn' 100 $deadline
    $errors = @($logged.entries | Where-Object level -eq 'error')
    $warnings = @($logged.entries | Where-Object level -eq 'warn')
    Write-Line ("playing {0}, frame {1}, {2} error(s), {3} warning(s) logged ({4:0.0}s)" -f $scene.path, $status.frameCount, $errors.Count, $warnings.Count, $clock.Elapsed.TotalSeconds)
    $errors | ForEach-Object { Format-ConsoleEntry $_ } | ForEach-Object { Write-Line $_ }
}

function Invoke-StopCommand($Options) {
    $deadline = New-Deadline ([double](Get-Option $Options 'Timeout' 120))
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    $status = Get-EditorStatus $deadline
    if ($status.playMode -eq 'stopped') { Exit-With 'already stopped' $ExitOk }
    $reply = Invoke-UnityCommand 'editor.playmode stop' @{} $deadline
    if (-not $reply.success) { Exit-With "error: $(Get-ErrorText $reply)" $ExitFailed }
    while ($true) {
        Start-Sleep -Milliseconds 300
        $status = Wait-EditorIdle $deadline
        if ($status.playMode -eq 'stopped' -and $status.status -eq 'ready') { break }
        if ([datetime]::UtcNow -gt $deadline) { Exit-With "error: timed out leaving Play mode (playMode $($status.playMode))" $ExitUnreachable }
    }
    Write-Line ('stopped ({0:0.0}s)' -f $clock.Elapsed.TotalSeconds)
}

function Invoke-ScreenshotCommand($Options) {
    $target = $Options.Positional | Select-Object -First 1
    if (-not $target) { Exit-With 'error: screenshot needs an output path, e.g. Temp/shot.png' $ExitUsage }
    $path = Resolve-ProjectPath $target
    New-Item -ItemType Directory -Force -Path (Split-Path $path -Parent) | Out-Null
    $parameters = @{ 'output-path' = $path; width = [int](Get-Option $Options 'Width' 1280); height = [int](Get-Option $Options 'Height' 720) }
    if ($Options.Camera) { $parameters.camera = $Options.Camera }
    $reply = Invoke-UnityCommand 'capture game_view' $parameters (New-Deadline 60)
    if (-not $reply.success) { Exit-With "error: $(Get-ErrorText $reply)" $ExitFailed }
    Write-Line ("saved {0} ({1}x{2}, source {3})" -f $reply.result.savedPath, $reply.result.width, $reply.result.height, $reply.result.source)
}

function Invoke-EvalCommand($Options) {
    $timeout = [double](Get-Option $Options 'Timeout' 30)
    $parameters = @{ timeout = $timeout }
    if ($Options.File) {
        $file = Resolve-ProjectPath $Options.File
        if (-not (Test-Path -LiteralPath $file)) { Exit-With "error: no file $file" $ExitUsage }
        $parameters.file = $file
    } else {
        $code = $Options.Positional -join ' '
        if (-not $code.Trim()) { Exit-With 'error: eval needs C# code or -File path.cs' $ExitUsage }
        $parameters.code = $code
    }
    $reply = Invoke-UnityCommand 'script eval' $parameters (New-Deadline ($timeout + 15))
    if (-not $reply.success) { Exit-With "error: $(Get-ErrorText $reply)" $ExitFailed }
    $result = $reply.result
    if ($Options.Json -or ($null -ne $result -and $result -isnot [string] -and $result -isnot [ValueType])) {
        Write-Line ($result | ConvertTo-Json -Depth 20 -Compress)
    } elseif ($null -eq $result) {
        Write-Line 'null'
    } else {
        Write-Line ([string]$result)
    }
}

function Invoke-BuildCommand($Options) {
    $timeout = [double](Get-Option $Options 'Timeout' 1800)
    $deadline = New-Deadline $timeout
    $status = Wait-EditorIdle (New-Deadline 120)
    if ($status.playMode -ne 'stopped') { Exit-With "error: the editor is in Play mode; run 'stop' first" $ExitUsage }
    if (-not (Invoke-Refresh 300)) { exit $ExitFailed }
    $folder = (Resolve-ProjectPath 'build') -replace '\\', '/'
    $buildOptions = if ($Options.Development) { 'UnityEditor.BuildOptions.Development' } else { 'UnityEditor.BuildOptions.None' }
    $code = @"
var scenes = System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(UnityEditor.EditorBuildSettings.scenes, s => s.enabled), s => s.path));
var exe = "$folder/" + UnityEditor.PlayerSettings.productName + ".exe";
var report = UnityEditor.BuildPipeline.BuildPlayer(new UnityEditor.BuildPlayerOptions { scenes = scenes, locationPathName = exe, target = UnityEditor.BuildTarget.StandaloneWindows64, options = $buildOptions });
var errors = new System.Collections.Generic.List<string>();
foreach (var step in report.steps) foreach (var message in step.messages) if ((message.type == UnityEngine.LogType.Error || message.type == UnityEngine.LogType.Exception) && !errors.Contains(message.content)) errors.Add(message.content);
return new System.Collections.Generic.Dictionary<string, object> { ["result"] = report.summary.result.ToString(), ["path"] = report.summary.outputPath, ["scenes"] = string.Join(", ", scenes), ["seconds"] = report.summary.totalTime.TotalSeconds, ["megabytes"] = report.summary.totalSize / 1048576.0, ["warnings"] = report.summary.totalWarnings, ["errors"] = errors };
"@
    $clock = [System.Diagnostics.Stopwatch]::StartNew()
    $reply = Invoke-UnityCommand 'script eval' @{ code = $code; timeout = $timeout } $deadline -IgnoreDialogs
    if (-not $reply.success) { Exit-With "FAILED: build did not run: $(Get-ErrorText $reply)" $ExitFailed }
    $result = $reply.result
    Wait-EditorIdle (New-Deadline 120) | Out-Null
    $verdict = if ($result.result -eq 'Succeeded') { 'ok' } else { 'FAILED' }
    Write-Line ("{0}: build {1}, {2} ({3:0} MB, {4:0}s build, {5:0}s total, {6} warning(s), {7} error(s))" -f $verdict, $result.result, $result.path, $result.megabytes, $result.seconds, $clock.Elapsed.TotalSeconds, $result.warnings, @($result.errors).Count)
    Write-Line "scenes: $($result.scenes)"
    @($result.errors) | Where-Object { $_ } | ForEach-Object { Write-Line "error: $_" }
    if ($verdict -ne 'ok') { exit $ExitFailed }
}

function Invoke-NativeButton($Button) {
    $invokePattern = $null
    if ($Button.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$invokePattern)) {
        $invokePattern.Invoke()
        return
    }
    if (-not ('UnityTools.Win32' -as [type])) {
        Add-Type -Name Win32 -Namespace UnityTools -MemberDefinition '[DllImport("user32.dll")] public static extern bool PostMessage(System.IntPtr hWnd, uint msg, System.IntPtr wParam, System.IntPtr lParam);'
    }
    $buttonClickMessage = 0x00F5
    [UnityTools.Win32]::PostMessage([System.IntPtr]$Button.Current.NativeWindowHandle, $buttonClickMessage, [System.IntPtr]::Zero, [System.IntPtr]::Zero) | Out-Null
}

function Get-OpenDialogs {
    $descriptor = Read-Descriptor
    if (-not $descriptor) { Exit-With 'error: no pipeline descriptor; is the editor running?' $ExitUnreachable }
    $native = @(Get-NativeDialogs $descriptor.pid)
    $mirrored = @()
    $reply = Send-Request 'GET' '/api/dialog' $null 5
    if ($reply.Reachable) { $mirrored = @($reply.Data.dialogs | Where-Object { $_ -and -not $_.dismissedAt }) }
    $nativeTitles = @($native | ForEach-Object { $_.title })
    @($native) + @($mirrored | Where-Object { $_.title -notin $nativeTitles })
}

function Invoke-DialogCommand($Options) {
    $open = @(Get-OpenDialogs)
    if (-not $Options.Press) {
        if ($open.Count -eq 0) { Write-Line 'no dialog'; return }
        Show-Dialogs $open
        exit $ExitDialog
    }
    if ($open.Count -eq 0) { Exit-With 'no dialog open' $ExitOk }
    $pressed = $false
    foreach ($dialog in @($open | Where-Object { $_.buttonElements })) {
        $button = $dialog.buttonElements | Where-Object { ($_.Current.Name -replace '&', '') -eq $Options.Press } | Select-Object -First 1
        if ($button) {
            Invoke-NativeButton $button
            $pressed = $true
            break
        }
    }
    if (-not $pressed) {
        Show-Dialogs $open
        Exit-With "error: no native dialog has a button '$($Options.Press)'" $ExitFailed
    }
    Start-Sleep -Milliseconds 700
    $after = @(Get-OpenDialogs)
    if ($after.Count -gt 0) { Show-Dialogs $after; Exit-With "pressed '$($Options.Press)', a dialog is still open" $ExitDialog }
    Write-Line "pressed '$($Options.Press)', no dialog open"
}

function Invoke-RawCommand([string[]]$Tokens) {
    if ($Tokens.Count -eq 0) { Exit-With 'error: cmd needs a pipeline command, e.g. cmd scene list_open' $ExitUsage }
    $response = Invoke-Api 'POST' '/api/exec' @{ argv = $Tokens } (New-Deadline 120) -NoRetryAfterDelivery
    Write-Line ($response.Data | ConvertTo-Json -Depth 30 -Compress)
    if (-not $response.Data.success) { exit $ExitFailed }
}

$command = if ($args.Count -gt 0) { [string]$args[0] } else { 'help' }
$rest = [string[]]@($args | Select-Object -Skip 1)

switch ($command) {
    'status' { Invoke-StatusCommand (Read-Options $rest @{ Json = 'switch' }) }
    'refresh' {
        $options = Read-Options $rest @{ Timeout = 'value' }
        if (-not (Invoke-Refresh ([double](Get-Option $options 'Timeout' 300)))) { exit $ExitFailed }
    }
    'console' { Invoke-ConsoleCommand (Read-Options $rest @{ Level = 'value'; Tail = 'value'; New = 'switch'; Stack = 'switch'; Clear = 'switch' }) }
    'test' { Invoke-TestCommand (Read-Options $rest @{ By = 'value'; NoRefresh = 'switch'; Timeout = 'value' }) }
    'play' { Invoke-PlayCommand (Read-Options $rest @{ Scene = 'value'; Save = 'switch'; Discard = 'switch'; Timeout = 'value' }) }
    'stop' { Invoke-StopCommand (Read-Options $rest @{ Timeout = 'value' }) }
    'screenshot' { Invoke-ScreenshotCommand (Read-Options $rest @{ Width = 'value'; Height = 'value'; Camera = 'value' }) }
    'eval' { Invoke-EvalCommand (Read-Options $rest @{ File = 'value'; Timeout = 'value'; Json = 'switch' }) }
    'dialog' { Invoke-DialogCommand (Read-Options $rest @{ Press = 'value' }) }
    'build' { Invoke-BuildCommand (Read-Options $rest @{ Development = 'switch'; Timeout = 'value' }) }
    'cmd' { Invoke-RawCommand $rest }
    { $_ -in 'help', '-h', '--help', '-?' } { Write-Line $HelpText }
    default { Exit-With "error: unknown command '$command'. Run: pwsh tools/unity.ps1 help" $ExitUsage }
}
exit $ExitOk
