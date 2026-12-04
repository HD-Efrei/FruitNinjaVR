param(
    [switch]$Quest,
    [string]$DeviceSerial,
    [string]$AvdName,
    [string]$SdkPath,
    [string]$ApkPath,
    [string]$UnityPath="$env:ProgramFiles\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe"
)
$ErrorActionPreference = 'Stop'
if (-not $ApkPath) {
    $apkName = if ($Quest) { 'FruitNinjaVR_Quest.apk' } else { 'FruitNinjaVR_Simulation.apk' }
    $ApkPath = Join-Path $PSScriptRoot "Android\$apkName"
    if (-not (Test-Path -LiteralPath $ApkPath)) { $ApkPath = Join-Path $PSScriptRoot "Builds\Distribution\Android\$apkName" }
}
if (-not (Test-Path -LiteralPath $ApkPath)) {
    $generator=Join-Path $PSScriptRoot 'GenererLivrables.ps1'
    if(-not (Test-Path -LiteralPath $generator)){throw 'APK absent : extrayez toute l archive des livrables.'}
    $target=if($Quest){'Android'}else{'AndroidSimulation'}
    & $generator -Cible $target -UnityPath $UnityPath | Out-Host
    if(-not (Test-Path -LiteralPath $ApkPath)){throw 'La compilation ne contient pas l APK demande.'}
}
if(-not $AvdName){$AvdName='FruitNinjaVR_Jeu'}
$setup=& (Join-Path $PSScriptRoot 'PreparerAndroid.ps1') -SdkPath $SdkPath -AvdName $AvdName -UnityPath $UnityPath -Casque:$Quest
$sdk=$setup.sdk
$adb = Join-Path $sdk 'platform-tools\adb.exe'
function Invoke-Adb([string[]]$Arguments) {
    & $adb @Arguments
    if ($LASTEXITCODE -ne 0) { throw ('ADB a echoue : ' + ($Arguments -join ' ')) }
}
function Get-Devices {
    $lines = & $adb devices
    @($lines | ForEach-Object { if ($_ -match '^(\S+)\s+device$') { $Matches[1] } })
}
if ($Quest) {
    $devices = @(Get-Devices | Where-Object { $_ -notmatch '^emulator-' })
    if (-not $DeviceSerial) {
        if ($devices.Count -ne 1) { throw 'Branchez un seul Quest et autorisez le debogage USB, ou indiquez -DeviceSerial.' }
        $DeviceSerial = $devices[0]
    }
    if ($DeviceSerial -notin $devices) { throw 'Ce casque est absent ou non autorise. Activez le mode developpeur puis autorisez le debogage USB.' }
} else {
    $devices = @(Get-Devices | Where-Object { $_ -match '^emulator-\d+$' })
    if ($DeviceSerial -and $DeviceSerial -notmatch '^emulator-\d+$') { throw 'Le mode simulation accepte uniquement un emulateur Android.' }
    if (-not $DeviceSerial) {
        $emulator = Join-Path $sdk 'emulator\emulator.exe'
        function Find-AvdSerial {
            foreach($serial in (Get-Devices | Where-Object {$_ -match '^emulator-\d+$'})){
                $name=@(& $adb -s $serial emu avd name) | ForEach-Object {$_.Trim()} | Where-Object {$_ -and $_ -ne 'OK'} | Select-Object -First 1
                if($name -eq $AvdName){return $serial}
            }
        }
        $DeviceSerial=Find-AvdSerial
        if(-not $DeviceSerial){
            Write-Host "Demarrage de l'emulateur $AvdName..."
            Start-Process -FilePath $emulator -ArgumentList @('-avd', $AvdName, '-gpu', 'host', '-feature', '-Vulkan', '-no-snapshot', '-no-boot-anim', '-cores', ([string][Math]::Min(4, [Environment]::ProcessorCount)), '-skin', '1280x720') -WindowStyle Normal | Out-Null
            $deadline = [DateTime]::UtcNow.AddMinutes(3)
            do {
                Start-Sleep -Seconds 2
                $DeviceSerial=Find-AvdSerial
            } while (-not $DeviceSerial -and [DateTime]::UtcNow -lt $deadline)
            if(-not $DeviceSerial){throw 'L appareil virtuel ne s est pas connecte. Verifiez l acceleration materielle.'}
        }
    }
    $deadline = [DateTime]::UtcNow.AddMinutes(3)
    do {
        $boot = & $adb -s $DeviceSerial shell getprop sys.boot_completed 2>$null
        if ($boot -match '^1$') { break }
        Start-Sleep -Seconds 2
    } while ([DateTime]::UtcNow -lt $deadline)
    if ($boot -notmatch '^1$') { throw 'Le demarrage de l emulateur a depasse trois minutes.' }
    if($setup.created){
        Invoke-Adb -Arguments @('-s',$DeviceSerial,'shell','settings','put','secure','immersive_mode_confirmations','confirmed')
    }
}
Write-Host "Installation sur $DeviceSerial..."
try {
    Invoke-Adb -Arguments @('-s', $DeviceSerial, 'install', '-r', $ApkPath)
} catch {
    Write-Warning 'Installation interrompue ; nouvelle tentative apres reconnexion ADB.'
    Start-Sleep -Seconds 2
    Invoke-Adb -Arguments @('-s', $DeviceSerial, 'install', '-r', $ApkPath)
}
Invoke-Adb -Arguments @('-s', $DeviceSerial, 'shell', 'am', 'force-stop', 'com.UnityTechnologies.com.unity.template.urpblank')
$package='com.UnityTechnologies.com.unity.template.urpblank'
function Start-Game {
    Invoke-Adb -Arguments @('-s',$DeviceSerial,'shell','am','start','-n',"$package/com.unity3d.player.UnityPlayerGameActivity")
}
Start-Game
if(-not $Quest){
    for($attempt=0;$attempt -lt 2;$attempt++){
        $windowDestroyed=$false
        $deadline=[DateTime]::UtcNow.AddSeconds(25)
        do{
            Start-Sleep -Seconds 2
            $gamePid=@(& $adb -s $DeviceSerial shell pidof $package) | Select-Object -First 1
            if(-not $gamePid){return}
            $unityLog=@(& $adb -s $DeviceSerial logcat -d --pid=$gamePid -s Unity)
            $windowDestroyed=[bool]($unityLog -match 'UnityApplication::DestroyInstance')
            if($windowDestroyed){break}
        }while([DateTime]::UtcNow -lt $deadline)
        if(-not $windowDestroyed){break}
        if($attempt -eq 1){throw 'La fenetre Unity ne reste pas active dans cet emulateur. Consultez adb logcat ; le lancement sur ce PC n est pas valide.'}
        Write-Warning 'Fenetre Unity interrompue au demarrage Android : une relance automatique est effectuee.'
        Invoke-Adb -Arguments @('-s',$DeviceSerial,'shell','am','force-stop',$package)
        $deadline=[DateTime]::UtcNow.AddSeconds(10)
        do{
            Start-Sleep -Milliseconds 250
            $gamePid=@(& $adb -s $DeviceSerial shell pidof $package) | Select-Object -First 1
        }while($gamePid -and [DateTime]::UtcNow -lt $deadline)
        if($gamePid){throw 'Le processus Android precedent ne s est pas ferme.'}
        Start-Game
    }
}
