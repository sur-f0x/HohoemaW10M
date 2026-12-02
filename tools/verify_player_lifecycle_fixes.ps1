$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
foreach($file in @('VideoPlayerPage.xaml','LivePlayerPage.xaml')){
 [xml]$doc=Get-Content (Join-Path $root ('NicoPlayerHohoema/Views/Classic/'+$file)) -Raw
 foreach($setter in $doc.SelectNodes('//*[local-name()="Setter" and @Target="LayoutRotateTranform.Angle" and @Value="90"]')){
  if(!$setter.ParentNode.ParentNode.SelectSingleNode('*[local-name()="VisualState.StateTriggers"]/*[local-name()="PlayerRotationTrigger" and @Enabled="{Binding IsForceLandscape.Value}" and @SmallWindow="{Binding IsSmallWindowModeEnable.Value}"]')){throw "Rotation must explicitly require the lock: $file"}
 }
 if(!$doc.SelectSingleNode('//*[local-name()="PlayerRotationTrigger" and @ForControl="True" and @Enabled="{Binding IsForceLandscape.Value}"]')){throw "Lock release control must remain reachable: $file"}
 if($doc.SelectSingleNode('//*[local-name()="MultiTrigger.Triggers"]/*[local-name()="StateTrigger"]')){throw "Native trigger cannot be used inside library MultiTrigger: $file"}
 if($file -eq 'VideoPlayerPage.xaml'){
  $overlay=$doc.SelectSingleNode('//*[@*[local-name()="Name"]="EndRecommendationOverlay"]')
  if(!$overlay -or $overlay.ParentNode.GetAttribute('Name','http://schemas.microsoft.com/winfx/2006/xaml') -ne 'UIControlLayout'){throw 'End recommendation must use the overlay viewport'}
  if(!$overlay.SelectSingleNode('.//*[local-name()="ScrollViewer" and @HorizontalContentAlignment="Stretch" and @HorizontalScrollMode="Disabled" and @VerticalScrollMode="Enabled"]')){throw 'End recommendation viewport is not bounded/scrollable'}
  if($overlay.SelectSingleNode('.//*[local-name()="Button" and (@MinWidth="240" or @MinWidth="180")]')){throw 'Fixed end-action width can overflow narrow viewports'}
 }
}
$app=[IO.File]::ReadAllText((Join-Path $root 'NicoPlayerHohoema/App.xaml.cs'))
if($app -notmatch '\.Consolidated\s*\+=.*CloseApplication\(classicPlayer,true\)' -or $app -notmatch 'CoreWindow\.Closed\s*\+=.*CloseApplication\(classicPlayer,false\)'){throw 'Explicit app-close notifications are not connected'}
if($app -match 'EnteredBackground\s*\+=.*CloseApplication'){throw 'Background transition must not terminate normal background playback'}
foreach($required in @('closing=true','player.Pause()','systemPlayback?.Shutdown()','home?.StopLive()','cancellation.Cancel()','finally{Exit();}')){
 if(!$app.Contains($required)){throw ('Missing close behavior: '+$required)}
}
Write-Output 'Player fix structure checks passed: close notifications, playback cleanup, bounded end actions, explicit rotation lock/release. This does not simulate task-switcher or touch behavior on Lumia.'
