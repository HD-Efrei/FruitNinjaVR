param(
    [ValidateSet('Windows','Android','AndroidSimulation','Comparaison','Tous')][string]$Cible='Tous',
    [string]$UnityPath="$env:ProgramFiles\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe",
    [switch]$SansCompilation
)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$distribution=Join-Path $root 'Builds\Distribution'
if (-not $SansCompilation) {
    if (-not (Test-Path -LiteralPath $UnityPath)) { throw 'Installez Unity 6000.4.2f1 ou indiquez -UnityPath.' }
    if (Test-Path -LiteralPath (Join-Path $root 'Temp\UnityLockfile')) { throw 'Fermez ce projet dans Unity avant le build automatique, ou utilisez Tools > Livrables dans l editeur.' }
    $logs=Join-Path $root 'Logs'
    New-Item -ItemType Directory -Path $logs -Force | Out-Null
    $targets=if($Cible -eq 'Comparaison'){@('Windows','AndroidSimulation')}elseif($Cible -eq 'Tous'){@('Windows','Android')}else{@($Cible)}
    foreach($target in $targets) {
        Write-Host "Generation $target : le premier import peut prendre plusieurs minutes..."
        $buildTarget=if($target -eq 'Windows'){'Win64'}else{'Android'}
        $log=Join-Path $logs "Distribution-$target.log"
        $process=Start-Process -FilePath $UnityPath -ArgumentList @('-batchmode','-quit','-accept-apiupdate',
            '-projectPath', ('"'+$root+'"'), '-buildTarget', $buildTarget,
            '-executeMethod', "DistributionBuild.Build$target", '-logFile', ('"'+$log+'"')) -WindowStyle Hidden -Wait -PassThru
        if($process.ExitCode -ne 0) { throw "La generation $target a echoue. Consultez $log" }
    }
}
New-Item -ItemType Directory -Path $distribution -Force | Out-Null
foreach($launcher in @('TesterProjet.cmd','LancerWindows.cmd','LancerSimulationVR.cmd','LancerAndroid.cmd','LancerAndroid.ps1','PreparerAndroid.ps1')) {
    Copy-Item -LiteralPath (Join-Path $root $launcher) -Destination (Join-Path $distribution $launcher) -Force
}
$comparison=Join-Path $distribution 'Comparaison builds'
New-Item -ItemType Directory -Path $comparison -Force | Out-Null
$comparisonFiles=@('LancerComparaison.cmd','Comparer.ps1','CreerRapport.ps1','README.md')
foreach($file in $comparisonFiles){
    Copy-Item -LiteralPath (Join-Path $root "Comparaison builds\$file") -Destination (Join-Path $comparison $file) -Force
}
$notice=@'
Fruit Ninja VR - Livrables

Point d entree : double-cliquer sur TesterProjet.cmd (Windows, Android sur PC, Quest).

Windows : lancer LancerWindows.cmd ou Windows/FruitNinjaVR.exe.
Le menu propose Clavier/souris et Casque VR. Echap/F1 ouvre les parametres.
Le clavier fonctionne sans Meta XR Simulator. Le casque necessite un PC et un runtime OpenXR compatibles.
Conserver tout le dossier Windows avec l'executable.

Android : Android/FruitNinjaVR_Quest.apk est destine au casque ARM64.
Android/FruitNinjaVR_Simulation.apk est destine a l'emulateur PC x86-64.
Les deux APK utilisent le meme projet et les effets Quest, avec un demarrage XR adapte.
Sur Quest, installer avec ADB/SideQuest, apres activation du mode developpeur et autorisation USB.
Ouvrir le jeu dans les sources inconnues du casque. La VR demarre automatiquement.
Sans casque : double-cliquer sur LancerAndroid.cmd.
Le lanceur reutilise un SDK complet ou prepare les composants manquants dans le profil utilisateur.
Unity 6000.4.2f1 avec Android Build Support, SDK/NDK et OpenJDK suffit pour cette preparation : Android Studio n est pas requis.
Premier lancement : Internet, plusieurs Go de disque et acceptation des licences Google si demandees.
La virtualisation et Windows Hypervisor Platform doivent etre disponibles ; un redemarrage peut etre necessaire sur un nouveau PC.
Le lanceur peut aussi installer sur Quest : powershell -ExecutionPolicy Bypass -File .\LancerAndroid.ps1 -Quest
L'option -SdkPath indique un SDK non standard ; -DeviceSerial selectionne un appareil.

Le simulateur ne valide pas les performances ni le tracking materiel d'un casque.
La validation sur casque reel reste a effectuer. Voir le README du depot pour les sources et les commandes.

Comparaison automatique : ouvrir Comparaison builds/LancerComparaison.cmd.
Le programme mesure Windows natif puis trois profils de ressources Android emules sur ce PC. Les composants Android sont prepares par le meme lanceur.
Ces profils ne reproduisent pas de vrais telephones ; les resultats ne constituent pas une mesure des performances d'un Quest.
'@
$notice | Set-Content -LiteralPath (Join-Path $distribution 'LIRE_AVANT.txt') -Encoding UTF8
$exe=Join-Path $distribution 'Windows\FruitNinjaVR.exe'
$apk=Join-Path $distribution 'Android\FruitNinjaVR_Quest.apk'
$simulation=Join-Path $distribution 'Android\FruitNinjaVR_Simulation.apk'
if($Cible -in @('Comparaison','Tous') -and (Test-Path -LiteralPath $exe) -and (Test-Path -LiteralPath $simulation)) {
    $assembly=Join-Path $distribution 'Windows\FruitNinjaVR_Data\Managed\Assembly-CSharp.dll'
    @{protocol=2;windowsSha256=(Get-FileHash -LiteralPath $assembly).Hash;androidSha256=(Get-FileHash -LiteralPath $simulation).Hash} |
        ConvertTo-Json | Set-Content -LiteralPath (Join-Path $distribution 'Comparaison-protocole.json') -Encoding UTF8
}
if(Test-Path -LiteralPath $exe) {
    Compress-Archive -Path (Join-Path $distribution 'Windows\*') -DestinationPath (Join-Path $root 'Builds\FruitNinjaVR_Windows.zip') -CompressionLevel Optimal -Force
}
if((Test-Path -LiteralPath $exe) -and (Test-Path -LiteralPath $apk) -and (Test-Path -LiteralPath $simulation)) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $files=@(Get-ChildItem -LiteralPath (Join-Path $distribution 'Windows') -File -Recurse)
    $files+=@(Get-Item -LiteralPath $apk,$simulation)
    $files+=@(Get-Item -LiteralPath (Join-Path $distribution 'TesterProjet.cmd'),
        (Join-Path $distribution 'LancerWindows.cmd'),(Join-Path $distribution 'LancerSimulationVR.cmd'),
        (Join-Path $distribution 'LancerAndroid.cmd'),(Join-Path $distribution 'LancerAndroid.ps1'),
        (Join-Path $distribution 'PreparerAndroid.ps1'),(Join-Path $distribution 'LIRE_AVANT.txt'))
    $protocol=Join-Path $distribution 'Comparaison-protocole.json'
    if(Test-Path -LiteralPath $protocol){$files+=Get-Item -LiteralPath $protocol}
    foreach($file in $comparisonFiles){$files+=Get-Item -LiteralPath (Join-Path $comparison $file)}
    $archivePath=Join-Path $root 'Builds\FruitNinjaVR_Livrables.zip'
    $stream=[IO.File]::Open($archivePath,[IO.FileMode]::Create)
    $archive=New-Object IO.Compression.ZipArchive($stream,[IO.Compression.ZipArchiveMode]::Create)
    try{
        foreach($file in $files){
            $entry=$file.FullName.Substring($distribution.Length+1).Replace('\','/')
            [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$file.FullName,$entry,[IO.Compression.CompressionLevel]::Optimal) | Out-Null
        }
    }finally{$archive.Dispose();$stream.Dispose()}
}
Get-ChildItem -LiteralPath (Join-Path $root 'Builds') -Filter 'FruitNinjaVR_*.zip' | Select-Object Name,Length
