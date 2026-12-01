param([Parameter(Mandatory=$true)][string]$Dossier)
$ErrorActionPreference='Stop'
$conditions=Get-Content -LiteralPath (Join-Path $Dossier 'Conditions.json') -Raw | ConvertFrom-Json
if($conditions.protocol -ne 2 -or @($conditions.profiles).Count -ne 3){throw 'Ce rapport demande le protocole a trois profils Android.'}
function Escape($value){[System.Net.WebUtility]::HtmlEncode([string]$value)}
function Number($value,[int]$digits=2){([double]$value).ToString("F$digits",[Globalization.CultureInfo]::InvariantCulture)}
function Entry($label,$folder,$profile){
    $report=Get-Content -LiteralPath (Join-Path $Dossier "$folder\Resultats.json") -Raw | ConvertFrom-Json
    $seconds=($report.passes | Measure-Object measuredSeconds -Sum).Sum
    $frames=($report.passes | Measure-Object frames -Sum).Sum
    if($seconds -le 0 -or $frames -le 0){throw "Aucune mesure exploitable pour $label"}
    $range=$report.passes | Measure-Object meanMs -Maximum -Minimum
    $stable=$range.Minimum -gt 0 -and $range.Maximum/$range.Minimum -le 1.2
    $image=if($folder -eq 'Windows'){'Windows.png'}else{'Android.png'}
    [pscustomobject]@{label=$label;folder=$folder;profile=$profile;report=$report;fps=$frames/$seconds;ms=1000*$seconds/$frames;p95=($report.passes | Measure-Object p95Ms -Average).Average;stable=$stable;variation=100*($range.Maximum/$range.Minimum-1);image="$folder/$image";capture=(Test-Path -LiteralPath (Join-Path $Dossier "$folder\$image"))}
}
$entries=@(Entry 'Windows natif' 'Windows' $null)
foreach($profile in @($conditions.profiles | Sort-Object cores)){$entries+=Entry $profile.label $profile.folder $profile}
$windows=$entries[0].report
$scenarioValid=@($conditions.otherEmulators).Count -eq 0
foreach($entry in $entries){
    $r=$entry.report
    $same=$r.assetSignature -eq $windows.assetSignature -and $r.seed -eq $windows.seed -and $r.width -eq $windows.width -and $r.height -eq $windows.height -and $r.warmupSeconds -eq 15 -and $r.measurementSeconds -eq 20
    $resourceMatch=$null -eq $entry.profile -or $r.processorCount -eq $entry.profile.cores
    $scenarioValid=$scenarioValid -and $r.completed -and $r.buildComparison -and $r.validForComparison -and $same -and $entry.capture -and (-not $r.frameTimingEnabled) -and $resourceMatch
}
$stable=@($entries | Where-Object {-not $_.stable}).Count -eq 0
$captures=@($entries | Where-Object {-not $_.capture}).Count -eq 0
$valid=$scenarioValid -and $stable
$status=if($valid){'Scenario termine, captures presentes et variation entre passages inferieure ou egale a 20 %.'}elseif($scenarioValid){'Scenario termine, mais certains passages restent instables. Resultats descriptifs ; ne pas conclure sur leur classement.'}else{'Controles incomplets : verifier les donnees brutes, les ressources, le focus, les coupes, les captures et l absence de statistiques GPU.'}
$columns=($entries | ForEach-Object {'<th>'+(Escape $_.label)+'</th>'}) -join ''
$definitions=@(
    @{label='FPS moyens (images / temps mesure)';value={param($e) Number $e.fps 1}},
    @{label='Temps moyen entre images (ms)';value={param($e) Number $e.ms}},
    @{label='Moyenne du 95e percentile par passage (ms)';value={param($e) Number $e.p95}},
    @{label='FPS par passage : minimum / maximum';value={param($e) (Number (($e.report.passes | Measure-Object fps -Minimum).Minimum) 1)+' / '+(Number (($e.report.passes | Measure-Object fps -Maximum).Maximum) 1)}},
    @{label='Variation entre temps moyens des passages';value={param($e) (Number $e.variation 1)+' %'}},
    @{label='Stabilite (seuil 20 %)';value={param($e) if($e.stable){'Stable'}else{'Non stabilise'}}},
    @{label='Resolution de sortie';value={param($e) "$($e.report.width) x $($e.report.height)"}},
    @{label='Limite FPS demandee';value={param($e) if($e.report.targetFrameRate -lt 0){'Aucune'}else{[string]$e.report.targetFrameRate}}},
    @{label='Processeurs logiques annonces';value={param($e) [string]$e.report.processorCount}},
    @{label='RAM demandee a l emulateur (Mo)';value={param($e) if($e.profile){[string]$e.profile.ramMB}else{'Sans VM'}}},
    @{label='RAM annoncee par le systeme (Mo)';value={param($e) [string]$e.report.ramMB}},
    @{label='Pipeline / qualite';value={param($e) "$($e.report.renderer) / $($e.report.quality)"}},
    @{label='API graphique';value={param($e) $e.report.graphicsApi}},
    @{label='GPU annonce';value={param($e) $e.report.gpu}}
)
$rows=foreach($definition in $definitions){
    $cells=foreach($entry in $entries){'<td>'+(Escape (& $definition.value $entry))+'</td>'}
    '<tr><th>'+(Escape $definition.label)+'</th>'+($cells -join '')+'</tr>'
}
$maximum=($entries | Measure-Object fps -Maximum).Maximum
$bars=foreach($entry in $entries){'<div class="barlabel">'+(Escape $entry.label)+' : '+(Number $entry.fps 1)+' FPS</div><div class="bar" style="width:'+(Number (100*$entry.fps/$maximum) 1)+'%"></div>'}
$passes=foreach($entry in $entries){
    foreach($pass in $entry.report.passes){'<tr><td>'+(Escape $entry.label)+'</td><td>'+$pass.order+'</td><td>'+(Number $pass.fps 1)+'</td><td>'+(Number $pass.meanMs)+'</td><td>'+$pass.fruitCuts+'</td><td>'+$pass.bombCuts+'</td><td>'+$pass.unfocusedFrames+'</td></tr>'}
}
$images=foreach($entry in $entries){'<figure><figcaption>'+(Escape $entry.label)+'</figcaption><img src="'+$entry.image+'" alt="Effets en jeu"></figure>'}
$links=foreach($entry in $entries){'<li>'+(Escape $entry.label)+' : <a href="'+$entry.folder+'/Resultats.json">JSON</a> - <a href="'+$entry.folder+'/Images.csv">CSV</a></li>'}
$hostDescription=Escape ($windows.cpu+' / '+$windows.gpu+' / '+$windows.ramMB+' Mo / '+$windows.operatingSystem)
$html=@"
<!doctype html><html lang="fr"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Fruit Ninja VR - Comparaison des configurations</title><style>
body{font:16px system-ui,sans-serif;background:#f4f6fa;color:#1c293a;margin:0}main{max-width:1380px;margin:auto;padding:28px}h1{margin-bottom:8px}p{line-height:1.55}.note{background:#fff1cf;border-left:5px solid #c18300;padding:16px}.status{padding:14px;background:white;border-left:5px solid #446280}.scroll{overflow:auto}table{border-collapse:collapse;width:100%;background:white;margin:20px 0;font-size:14px}td,th{text-align:left;border-bottom:1px solid #dfe5ed;padding:11px;vertical-align:top}thead{background:#233b56;color:white}th{font-weight:600}.bars{background:white;padding:20px}.bar{background:#2a6ab1;height:20px;margin:6px 0 15px;min-width:2px}.images{display:grid;grid-template-columns:repeat(2,minmax(0,1fr));gap:18px}.images figure{margin:0}.images img{width:100%;border-radius:5px}a{color:#15569b}.small{font-size:14px;color:#526174}@media(max-width:750px){main{padding:12px}.images{grid-template-columns:1fr}}
</style><main><h1>Comparaison des builds Fruit Ninja VR</h1><p>Windows natif et trois configurations Android virtuelles executes successivement sur le meme PC.</p>
<p class="note"><strong>Limites :</strong> les profils limite, intermediaire et renforce font varier les processeurs virtuels et la RAM. Ils ne reproduisent pas les puces de vrais telephones bas, milieu ou haut de gamme. Android inclut le cout de l'emulation et reste plafonne par son affichage. Ces chiffres ne predisent pas les performances d'un Quest ; aucun test sur casque reel n'est realise ici.</p>
<p class="status">$(Escape $status)</p><p class="small">PC hote : $hostDescription</p>
<p>Trois passages par configuration : 15 secondes d'echauffement puis 20 secondes mesurees, apres 30 secondes supplementaires de stabilisation Android. Meme camera 1280 x 720, memes trajectoires, 40 coupes de fruits et 7 bombes par passage. Les FPS et temps d'image sont chronometres sans requetes de mesure GPU. Les captures sont prises hors mesure.</p>
<div class="bars">$($bars -join "`n")</div>
<div class="scroll"><table><thead><tr><th>Mesure / condition</th>$columns</tr></thead><tbody>$($rows -join "`n")</tbody></table></div>
<h2>Captures des effets</h2><div class="images">$($images -join "`n")</div>
<h2>Detail des passages</h2><div class="scroll"><table><thead><tr><th>Configuration</th><th>Passage</th><th>FPS</th><th>ms / image</th><th>Fruits</th><th>Bombes</th><th>Images hors focus</th></tr></thead><tbody>$($passes -join "`n")</tbody></table></div>
<p class="small">L'ordre exact et les empreintes des builds figurent dans les conditions. La RAM annoncee par Android peut differer de la demande. Les profils changent simultanement la RAM et les processeurs virtuels : une difference ne peut pas etre attribuee a un seul de ces parametres. Les mesures ne remplacent pas le parcours manuel du jeu et des fonctions VR.</p>
<ul>$($links -join "`n")</ul><p><a href="Conditions.json">Conditions et empreintes des builds</a></p></main></html>
"@
$html | Set-Content -LiteralPath (Join-Path $Dossier 'Comparaison.html') -Encoding UTF8
$profileResults=@($entries | Where-Object {$_.profile} | ForEach-Object {@{id=$_.profile.id;label=$_.label;cores=$_.profile.cores;ramMB=$_.profile.ramMB;fps=$_.fps;meanMs=$_.ms;stable=$_.stable;variationPercent=$_.variation}})
@{protocol=2;valid=$valid;scenarioValid=$scenarioValid;capturesPresent=$captures;stableWithin20Percent=$stable;windowsFPS=$entries[0].fps;windowsMeanMs=$entries[0].ms;profiles=$profileResults;scope=$conditions.scope} |
    ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $Dossier 'Comparaison.json') -Encoding UTF8
