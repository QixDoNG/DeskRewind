# Windows only. Invoke explicitly for the current account. No admin token or password.
[CmdletBinding(DefaultParameterSetName='Status')]
param(
    [Parameter(Mandatory,ParameterSetName='Enable')][switch]$Enable,
    [Parameter(Mandatory,ParameterSetName='Disable')][switch]$Disable,
    [Parameter(Mandatory,ParameterSetName='Enable')][string]$Program
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version Latest
$account=[System.Security.Principal.WindowsIdentity]::GetCurrent()
$sid=$account.User.Value
$name='DeskRewind-Compatibility-'+$sid
$description='DeskRewind per-user compatibility check. Reads public Codex release data and tests the local engine in a disposable home.'
$existing=Get-ScheduledTask -TaskPath '\' -ErrorAction Stop | Where-Object TaskName -eq $name
if ($existing -and ($existing.Description -ne $description -or @($existing.Actions).Count -ne 1 -or
    $existing.Actions[0].Arguments -ne '--compat-daily' -or $existing.Principal.UserId -notin @($sid,$account.Name,$env:USERNAME))) {
    throw 'An unrelated task uses this task name. No changes made.'
}
if ($Disable) {
    if ($existing) { Unregister-ScheduledTask -TaskName $name -TaskPath '\' -Confirm:$false }
    return
}
if ($Enable) {
    $item=Get-Item -LiteralPath $Program -ErrorAction Stop
    if ($item.PSIsContainer -or $item.Extension -ne '.exe' -or $item.FullName -notmatch '^[A-Za-z]:\\' -or
        $item.VersionInfo.ProductName -notlike 'DeskRewind*' -or
        [version]$item.VersionInfo.FileVersion -lt [version]'0.4.8.0') {
        throw 'Select a local DeskRewind Studio executable version 0.4.8 or newer.'
    }
    $action=New-ScheduledTaskAction -Execute $item.FullName -Argument '--compat-daily' -WorkingDirectory $item.DirectoryName
    $login=New-ScheduledTaskTrigger -AtLogOn -User $account.Name
    $login.Delay='PT1M'
    $daily=New-ScheduledTaskTrigger -Daily -At ([DateTime]::Today.AddHours(9))
    $principal=New-ScheduledTaskPrincipal -UserId $sid -LogonType Interactive -RunLevel Limited
    $settings=New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -StartWhenAvailable -MultipleInstances IgnoreNew -ExecutionTimeLimit (New-TimeSpan -Minutes 4) -RestartCount 2 -RestartInterval (New-TimeSpan -Minutes 30)
    $task=New-ScheduledTask -Action $action -Trigger @($login,$daily) -Principal $principal -Settings $settings -Description $description
    Register-ScheduledTask -TaskName $name -TaskPath '\' -InputObject $task -Force | Out-Null
    $existing=Get-ScheduledTask -TaskName $name -TaskPath '\'
    if ($existing.Actions[0].Execute -ne $item.FullName -or $existing.Actions[0].Arguments -ne '--compat-daily' -or
        $existing.Principal.RunLevel -ne 'Limited' -or @($existing.Triggers).Count -ne 2) {
        throw 'Registration read-back did not match the requested settings.'
    }
}
if ($existing) {
    $info=Get-ScheduledTaskInfo -InputObject $existing
    [PSCustomObject]@{State=$existing.State;Program=$existing.Actions[0].Execute;Arguments=$existing.Actions[0].Arguments;
        RunLevel=$existing.Principal.RunLevel;AtLogin=(@($existing.Triggers|Where-Object {$_.CimClass.CimClassName -eq 'MSFT_TaskLogonTrigger'}).Count -eq 1);
        NextRunTime=$info.NextRunTime;LastTaskResult=$info.LastTaskResult}
} else { Write-Output 'DeskRewind compatibility task is not registered.' }
