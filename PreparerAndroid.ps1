param(
    [string]$SdkPath,
    [string]$AvdName='FruitNinjaVR_Jeu',
    [string]$UnityPath="$env:ProgramFiles\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe",
    [switch]$Casque,
    [switch]$VerifierSeulement
)
$ErrorActionPreference='Stop'
$image='system-images;android-34;google_apis;x86_64'
$imageDirectory='system-images\android-34\google_apis\x86_64'
$localSdk=Join-Path $env:LOCALAPPDATA 'FruitNinjaVR\AndroidSdk'
$unityAndroid=Join-Path (Split-Path -Parent $UnityPath) 'Data\PlaybackEngines\AndroidPlayer'
$candidates=@($SdkPath,$env:ANDROID_SDK_ROOT,$env:ANDROID_HOME,$localSdk,
    "$env:LOCALAPPDATA\Android\Sdk",(Join-Path $unityAndroid 'SDK')) |
    Where-Object {$_} | Select-Object -Unique
function Has-Components([string]$Path) {
    if(-not (Test-Path -LiteralPath (Join-Path $Path 'platform-tools\adb.exe'))){return $false}
    if($Casque){return $true}
    return (Test-Path -LiteralPath (Join-Path $Path 'emulator\emulator.exe')) -and
        (Test-Path -LiteralPath (Join-Path $Path "$imageDirectory\package.xml")) -and
        (Test-Path -LiteralPath (Join-Path $Path 'cmdline-tools'))
}
if($SdkPath){$sdk=$SdkPath}else{$sdk=$candidates | Where-Object {Has-Components $_} | Select-Object -First 1}
if(-not $sdk){$sdk=$localSdk}
$ready=Has-Components $sdk
if($AvdName -notmatch '^[a-zA-Z0-9._-]+$'){throw 'Nom AVD invalide.'}
if($VerifierSeulement){
    [pscustomobject]@{sdk=$sdk;componentsReady=$ready;headset=[bool]$Casque;avd=$AvdName;installationRequired=(-not $ready)}
    return
}
if(-not $ready){
    if($SdkPath){throw 'Ce SDK est incomplet. Retirez -SdkPath pour preparer automatiquement un SDK utilisateur, ou completez le SDK indique.'}
    $manager=$null
    foreach($candidate in $candidates){
        $tools=Join-Path $candidate 'cmdline-tools'
        if(Test-Path -LiteralPath $tools){
            $manager=Get-ChildItem -LiteralPath $tools -Filter sdkmanager.bat -Recurse -File | Select-Object -First 1
            if($manager){break}
        }
    }
    if(-not $manager){throw 'Ajoutez Android Build Support, OpenJDK et Android SDK & NDK Tools a Unity 6000.4.2f1 dans Unity Hub, puis relancez.'}
    $jdk=@((Join-Path $unityAndroid 'OpenJDK'),$env:JAVA_HOME,"$env:ProgramFiles\Android\Android Studio\jbr") |
        Where-Object {$_ -and (Test-Path -LiteralPath (Join-Path $_ 'bin\java.exe'))} | Select-Object -First 1
    if(-not $jdk){throw 'OpenJDK absent. Ajoutez le module OpenJDK a Unity depuis Unity Hub.'}
    Write-Host "Premier lancement : preparation des outils Android dans $sdk"
    Write-Host 'Un telechargement de plusieurs Go peut etre necessaire. Android Studio ne sera pas installe.'
    Write-Host 'Les licences Google seront affichees si necessaire : lisez-les et repondez vous-meme y ou n.'
    New-Item -ItemType Directory -Path $sdk -Force | Out-Null
    $sourceTools=Split-Path -Parent (Split-Path -Parent $manager.FullName)
    $targetTools=Join-Path $sdk ('cmdline-tools\'+(Split-Path -Leaf $sourceTools))
    if(-not (Test-Path -LiteralPath (Join-Path $targetTools 'bin\sdkmanager.bat'))){
        New-Item -ItemType Directory -Path (Split-Path -Parent $targetTools) -Force | Out-Null
        Copy-Item -LiteralPath $sourceTools -Destination $targetTools -Recurse -Force
    }
    $previousJava=$env:JAVA_HOME
    $previousDebug=$env:DEBUG
    try{
        $env:JAVA_HOME=$jdk
        $env:DEBUG=$null
        $packages=if($Casque){@('platform-tools')}else{@('platform-tools','emulator',$image)}
        & (Join-Path $targetTools 'bin\sdkmanager.bat') "--sdk_root=$sdk" @packages | Out-Host
        if($LASTEXITCODE -ne 0 -or -not (Has-Components $sdk)){
            throw 'Preparation Android incomplete. Verifiez Internet, l espace disque et l acceptation des licences, puis relancez.'
        }
    }finally{$env:JAVA_HOME=$previousJava;$env:DEBUG=$previousDebug}
}
if($Casque){[pscustomobject]@{sdk=$sdk;avd=$null;created=$false};return}
$emulator=Join-Path $sdk 'emulator\emulator.exe'
$acceleration=@(& $emulator -accel-check 2>&1)
if($LASTEXITCODE -ne 0){
    $acceleration | Out-Host
    throw 'Acceleration Android indisponible : activez la virtualisation du processeur et la fonctionnalite Windows Hypervisor Platform, puis redemarrez. Le lanceur ne modifie pas ces reglages systeme.'
}
$avds=@(& $emulator -list-avds | ForEach-Object {$_.Trim()} | Where-Object {$_})
if($LASTEXITCODE -ne 0){throw 'Impossible de lire la liste des appareils virtuels Android.'}
$created=$false
if($AvdName -notin $avds){
    $manager=Get-ChildItem -LiteralPath (Join-Path $sdk 'cmdline-tools') -Filter avdmanager.bat -Recurse -File | Select-Object -First 1
    if(-not $manager){throw 'avdmanager absent du SDK. Ajoutez Android SDK Command-line Tools ou utilisez le SDK fourni par Unity.'}
    $jdk=@((Join-Path $unityAndroid 'OpenJDK'),$env:JAVA_HOME,"$env:ProgramFiles\Android\Android Studio\jbr") |
        Where-Object {$_ -and (Test-Path -LiteralPath (Join-Path $_ 'bin\java.exe'))} | Select-Object -First 1
    if(-not $jdk){throw 'OpenJDK absent. Ajoutez le module OpenJDK dans Unity Hub.'}
    $previousJava=$env:JAVA_HOME
    $previousSdk=$env:ANDROID_HOME
    $previousDebug=$env:DEBUG
    try{
        $env:JAVA_HOME=$jdk
        $env:ANDROID_HOME=$sdk
        $env:DEBUG=$null
        Write-Host "Creation de l appareil virtuel $AvdName..."
        'no' | & $manager.FullName create avd --name $AvdName --package $image --device pixel_2 | Out-Host
        if($LASTEXITCODE -ne 0){throw 'Creation de l appareil virtuel impossible.'}
    }finally{$env:JAVA_HOME=$previousJava;$env:ANDROID_HOME=$previousSdk;$env:DEBUG=$previousDebug}
    $avdHome=if($env:ANDROID_AVD_HOME){$env:ANDROID_AVD_HOME}elseif($env:ANDROID_USER_HOME){Join-Path $env:ANDROID_USER_HOME 'avd'}else{Join-Path $env:USERPROFILE '.android\avd'}
    $ini=Join-Path $avdHome "$AvdName.ini"
    $pathLine=Get-Content -LiteralPath $ini -Encoding UTF8 | Where-Object {$_ -match '^path='} | Select-Object -First 1
    if(-not $pathLine){throw 'Chemin du nouvel appareil virtuel introuvable.'}
    $config=Join-Path $pathLine.Substring(5) 'config.ini'
    $values=@{'hw.lcd.width'='1280';'hw.lcd.height'='720';'hw.lcd.density'='160';'hw.ramSize'='2048';'hw.cpu.ncore'=([string][Math]::Min(4, [Environment]::ProcessorCount));'hw.keyboard'='yes';'hw.gpu.enabled'='yes';'hw.gpu.mode'='host';'showDeviceFrame'='no';'hw.initialOrientation'='landscape'}
    $lines=@(Get-Content -LiteralPath $config -Encoding UTF8)
    foreach($key in $values.Keys){$lines=@($lines | Where-Object {$_ -notmatch ('^'+[regex]::Escape($key)+'\s*=')});$lines+="$key = $($values[$key])"}
    [IO.File]::WriteAllLines($config,[string[]]$lines,(New-Object Text.UTF8Encoding($false)))
    $created=$true
}
[pscustomobject]@{sdk=$sdk;avd=$AvdName;created=$created}
