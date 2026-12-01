param(
    [string]$SdkPath,
    [string]$AvdName='FruitNinjaVR_Comparaison',
    [switch]$SansOuvrir,
    [switch]$GarderEmulateur
)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root=Split-Path -Parent $PSScriptRoot
$distribution=if(Test-Path -LiteralPath (Join-Path $root 'Windows\FruitNinjaVR.exe')){$root}else{Join-Path $root 'Builds\Distribution'}
$exe=Join-Path $distribution 'Windows\FruitNinjaVR.exe'
$assembly=Join-Path $distribution 'Windows\FruitNinjaVR_Data\Managed\Assembly-CSharp.dll'
$apk=Join-Path $distribution 'Android\FruitNinjaVR_Simulation.apk'
$manifest=Join-Path $distribution 'Comparaison-protocole.json'
$ready=$false
if((Test-Path -LiteralPath $manifest) -and (Test-Path -LiteralPath $assembly) -and (Test-Path -LiteralPath $apk)){
    $info=Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
    $ready=$info.protocol -eq 2 -and $info.windowsSha256 -eq (Get-FileHash -LiteralPath $assembly).Hash -and $info.androidSha256 -eq (Get-FileHash -LiteralPath $apk).Hash
}
if(-not $ready){
    $generator=Join-Path $root 'GenererLivrables.ps1'
    if(-not (Test-Path -LiteralPath $generator)){throw 'Reextrayez une archive recente des livrables : les builds de comparaison sont absents ou modifies.'}
    Write-Host 'Generation des builds compatibles avec le scenario de mesure. Fermez ce projet dans Unity.'
    & $generator -Cible Comparaison
}
if(Get-Process -Name Unity -ErrorAction SilentlyContinue){throw 'Fermez Unity avant les mesures pour eviter son cout en arriere-plan.'}
$setup=& (Join-Path $root 'PreparerAndroid.ps1') -SdkPath $SdkPath -AvdName $AvdName
$sdk=$setup.sdk
$adb=Join-Path $sdk 'platform-tools\adb.exe'
$emulator=Join-Path $sdk 'emulator\emulator.exe'
$package='com.UnityTechnologies.com.unity.template.urpblank'
function Adb([string[]]$Arguments){
    $lines=& $adb @Arguments
    if($LASTEXITCODE -ne 0){throw ('ADB : '+($Arguments -join ' '))}
    $lines
}
function Devices{
    @((& $adb devices) | ForEach-Object {if($_ -match '^(emulator-\d+)\s+device$'){$Matches[1]}})
}
function AvdSerial{
    foreach($serial in (Devices)){
        $name=@(Adb -Arguments @('-s',$serial,'emu','avd','name')) | ForEach-Object {$_.Trim()} | Where-Object {$_ -and $_ -ne 'OK'} | Select-Object -First 1
        if($name -eq $AvdName){return $serial}
    }
}
if($AvdName -notmatch '^[a-zA-Z0-9._-]+$'){throw 'Nom AVD invalide.'}
$selected=AvdSerial
if($selected){
    Write-Host "Fermeture de l'AVD selectionne ($AvdName) avant la mesure Windows."
    Adb -Arguments @('-s',$selected,'emu','kill') | Out-Null
    $deadline=[DateTime]::UtcNow.AddSeconds(30)
    while((Devices) -contains $selected){if([DateTime]::UtcNow -gt $deadline){throw 'L emulateur ne s est pas ferme.'};Start-Sleep -Seconds 1}
}
$others=@(Devices)
if($others.Count){Write-Warning 'D autres emulateurs sont ouverts. Leur presence sera signalee dans le rapport ; fermez-les pour une mesure sans cette interference.'}
$avdHome=if($env:ANDROID_AVD_HOME){$env:ANDROID_AVD_HOME}else{Join-Path $env:USERPROFILE '.android\avd'}
$avdIni=Join-Path $avdHome "$AvdName.ini"
if($AvdName -eq 'FruitNinjaVR_Comparaison' -and (Test-Path -LiteralPath $avdIni)){
    $pathLine=Get-Content -LiteralPath $avdIni -Encoding UTF8 | Where-Object {$_ -match '^path='} | Select-Object -First 1
    $config=Join-Path $pathLine.Substring(5) 'config.ini'
    $values=@{'hw.lcd.width'='1280';'hw.lcd.height'='720';'hw.lcd.density'='160';'hw.ramSize'='2048';'hw.cpu.ncore'='2';'hw.keyboard'='yes';'hw.gpu.enabled'='yes';'hw.gpu.mode'='host';'showDeviceFrame'='no';'hw.initialOrientation'='landscape'}
    $lines=@(Get-Content -LiteralPath $config -Encoding UTF8)
    foreach($key in $values.Keys){$lines=@($lines | Where-Object {$_ -notmatch ('^'+[regex]::Escape($key)+'\s*=')});$lines+="$key = $($values[$key])"}
    [IO.File]::WriteAllLines($config,[string[]]$lines,(New-Object Text.UTF8Encoding($false)))
}
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class ComparisonFocus {
 [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
 [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int c);
 [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);
 [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
 [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a,uint b,bool join);
 [DllImport("user32.dll")] static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 public static void Focus(IntPtr h) {
  uint p; uint other=GetWindowThreadProcessId(GetForegroundWindow(),out p), current=GetCurrentThreadId();
  if(current!=other) AttachThreadInput(current,other,true);
  ShowWindow(h,9);SetForegroundWindow(h);
  if(current!=other) AttachThreadInput(current,other,false);
  if(GetForegroundWindow()!=h) {
   keybd_event(18,0,0,UIntPtr.Zero);SetForegroundWindow(h);keybd_event(18,0,2,UIntPtr.Zero);
  }
 }
}
'@
$run=[DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss')+'-'+[Guid]::NewGuid().ToString('N').Substring(0,6)
$output=Join-Path $PSScriptRoot "Resultats\$run"
$profiles=@(
    @{id='Intermediaire';label='Android intermediaire';folder='Android-Intermediaire';cores=3;ramMB=3072},
    @{id='Limite';label='Android limite';folder='Android-Limite';cores=2;ramMB=2048},
    @{id='Renforce';label='Android renforce';folder='Android-Renforce';cores=4;ramMB=4096}
)
$winOutput=Join-Path $output 'Windows'
New-Item -ItemType Directory -Path $winOutput -Force | Out-Null
$conditions=@{protocol=2;dateUtc=[DateTime]::UtcNow.ToString('O');order=@('Windows')+@($profiles | ForEach-Object {$_.label});profiles=$profiles;avd=$AvdName;otherEmulators=$others;windowsExecutableSha256=(Get-FileHash -LiteralPath $exe).Hash;windowsAssemblySha256=(Get-FileHash -LiteralPath $assembly).Hash;androidApkSha256=(Get-FileHash -LiteralPath $apk).Hash;androidGraphics='OpenGLES3, GPU host, Vulkan emulateur desactive';androidSettlingSeconds=30;warmupSeconds=15;measurementSeconds=20;gpuTimingQueries=$false;scope='Windows natif et trois configurations virtuelles Android sur PC. Aucune reproduction des performances de telephones reels ou de Quest.'}
$conditions | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $output 'Conditions.json') -Encoding UTF8
$game=$null;$startedEmulator=$false;$serial=$null
function Close-Emulator {
    if(-not $serial){return}
    Adb -Arguments @('-s',$serial,'emu','kill') | Out-Null
    $deadline=[DateTime]::UtcNow.AddSeconds(40)
    while((Devices) -contains $serial){
        if([DateTime]::UtcNow -gt $deadline){throw 'L appareil virtuel precedent ne s est pas ferme.'}
        Start-Sleep -Seconds 1
    }
}
try{
    Write-Host '1/4 - Mesure Windows. Laissez la fenetre du jeu active.'
    $arguments=@('--build-benchmark',('"--vfx-output='+$winOutput+'"'),'-screen-fullscreen','0','-screen-width','1280','-screen-height','720','-logFile',('"'+(Join-Path $winOutput 'Execution.log')+'"'))
    $game=Start-Process -FilePath $exe -WorkingDirectory (Split-Path $exe -Parent) -ArgumentList $arguments -PassThru
    $deadline=[DateTime]::UtcNow.AddSeconds(20)
    do{$game.Refresh();if($game.MainWindowHandle -ne 0){[ComparisonFocus]::Focus($game.MainWindowHandle);break};Start-Sleep -Milliseconds 200}while(-not $game.HasExited -and [DateTime]::UtcNow -lt $deadline)
    $deadline=[DateTime]::UtcNow.AddMinutes(4)
    while(-not $game.HasExited){if([DateTime]::UtcNow -gt $deadline){throw 'Delai Windows depasse. Consultez Execution.log.'};Start-Sleep -Seconds 2;$game.Refresh()}
    $game.WaitForExit()
    if($game.ExitCode -ne 0 -or -not (Test-Path -LiteralPath (Join-Path $winOutput 'Resultats.json'))){throw 'Le scenario Windows a echoue.'}
    for($profileIndex=0;$profileIndex -lt $profiles.Count;$profileIndex++){
        $profile=$profiles[$profileIndex]
        $androidOutput=Join-Path $output $profile.folder
        New-Item -ItemType Directory -Path $androidOutput -Force | Out-Null
        Write-Host ("{0}/4 - {1} : {2} processeurs virtuels, {3} Mo de RAM." -f ($profileIndex+2),$profile.label,$profile.cores,$profile.ramMB)
        $serial=$null
        Start-Process -FilePath $emulator -ArgumentList @('-avd',$AvdName,'-gpu','host','-feature','-Vulkan','-no-snapshot','-no-boot-anim','-no-audio','-camera-back','none','-camera-front','none','-memory',([string]$profile.ramMB),'-cores',([string]$profile.cores),'-skin','1280x720') -WindowStyle Normal | Out-Null
        $startedEmulator=$true
        $deadline=[DateTime]::UtcNow.AddMinutes(4)
        do{Start-Sleep -Seconds 2;$serial=AvdSerial}while(-not $serial -and [DateTime]::UtcNow -lt $deadline)
        if(-not $serial){throw 'L emulateur ne s est pas connecte a ADB.'}
        $launcher=Join-Path $root 'LancerAndroid.ps1'
        & $launcher -SdkPath $sdk -AvdName $AvdName -DeviceSerial $serial -ApkPath $apk
        $vm=Get-Process -Name qemu-system-x86_64 -ErrorAction SilentlyContinue | Where-Object {$_.MainWindowTitle -like "*$AvdName*"} | Select-Object -First 1
        if($vm -and $vm.MainWindowHandle -ne 0){[ComparisonFocus]::Focus($vm.MainWindowHandle)}
        Write-Host 'Stabilisation Android : 30 secondes avant le scenario.'
        $deadline=[DateTime]::UtcNow.AddSeconds(30)
        while([DateTime]::UtcNow -lt $deadline){Start-Sleep -Seconds 2}
        Adb -Arguments @('-s',$serial,'shell','am','force-stop',$package) | Out-Null
        $deadline=[DateTime]::UtcNow.AddSeconds(10)
        do{
            Start-Sleep -Milliseconds 250
            $gameProcessId=@(& $adb -s $serial shell pidof $package) | Select-Object -First 1
        }while($gameProcessId -and [DateTime]::UtcNow -lt $deadline)
        if($gameProcessId){throw 'Le jeu precedent ne s est pas ferme.'}
        $profileRun=$run+'-'+$profile.id
        Adb -Arguments @('-s',$serial,'shell','am','start','-n',"$package/com.unity3d.player.UnityPlayerGameActivity",'--ez','fruitninja_build_benchmark','true','--es','fruitninja_benchmark_run',$profileRun) | Out-Null
        $remote="/sdcard/Android/data/$package/files/ComparaisonBuilds/$profileRun"
        $deadline=[DateTime]::UtcNow.AddMinutes(5)
        do{
            Start-Sleep -Seconds 2
            $done=Adb -Arguments @('-s',$serial,'shell',"if [ -f '$remote/Resultats.json' ]; then echo ready; fi")
        }while($done -notcontains 'ready' -and [DateTime]::UtcNow -lt $deadline)
        if($done -notcontains 'ready'){throw ('Delai depasse pour '+$profile.label+'. Les mesures terminees sont conservees.')}
        foreach($file in @('Resultats.json','Images.csv','Android.png')){Adb -Arguments @('-s',$serial,'pull',"$remote/$file",(Join-Path $androidOutput $file)) | Out-Null}
        if($profileIndex -lt $profiles.Count-1 -or -not $GarderEmulateur){Close-Emulator;$serial=$null;$startedEmulator=$false}
    }
    & (Join-Path $PSScriptRoot 'CreerRapport.ps1') -Dossier $output
    $summary=Get-Content -LiteralPath (Join-Path $output 'Comparaison.json') -Raw | ConvertFrom-Json
    Write-Host ('Windows : {0:N1} FPS' -f $summary.windowsFPS)
    foreach($profileResult in $summary.profiles){Write-Host ('{0} : {1:N1} FPS ; stable : {2}' -f $profileResult.label,$profileResult.fps,$profileResult.stable)}
    Write-Host "Rapport : $output\Comparaison.html"
    if(-not $summary.valid){Write-Warning 'Le rapport signale des controles non satisfaits. Ne presentez pas ces mesures comme un essai valide.'}
    if(-not $summary.stableWithin20Percent){Write-Warning 'Les passages varient de plus de 20 %. Relancez apres echauffement avant de conclure sur les performances.'}
    if(-not $SansOuvrir){Start-Process -FilePath (Join-Path $output 'Comparaison.html') | Out-Null}
}catch{
    $_.Exception.Message | Set-Content -LiteralPath (Join-Path $output 'Erreur.txt') -Encoding UTF8
    throw
}finally{
    if($game -and -not $game.HasExited){Stop-Process -Id $game.Id}
    if($startedEmulator -and -not $GarderEmulateur -and $serial){& $adb -s $serial emu kill | Out-Null}
}
