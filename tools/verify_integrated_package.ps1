param([Parameter(Mandatory=$true)][string]$PackagePath)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive=[IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $PackagePath).Path)
try {
 $bad=@($archive.Entries | Where-Object {$_.FullName -notmatch '^Assets/LibLisencies/' -and $_.FullName -match '(?i)(community|twitter|donat|legacy|ffmpeg|mntone|prism)'})
 if($bad.Count){throw 'Unexpected legacy/removed feature artifacts in APPX'}
 if(!($archive.Entries | Where-Object FullName -eq 'AppxSignature.p7x')){throw 'APPX is not signed'}
 $entry=$archive.GetEntry('AppxManifest.xml');$reader=New-Object IO.StreamReader($entry.Open())
 try{[xml]$manifest=$reader.ReadToEnd()}finally{$reader.Dispose()}
 if($manifest.Package.Identity.Name -ne 'Hohoema.Mobile.PlaybackProbe'){throw 'Unexpected package identity; local-data continuity would change'}
 if($manifest.Package.Identity.ProcessorArchitecture -ne 'arm'){throw 'Expected ARM32'}
 if($manifest.Package.Applications.Application.EntryPoint -ne 'NicoPlayerHohoema.App'){throw 'Not the integrated application entry point'}
 $family=$manifest.Package.Dependencies.TargetDeviceFamily
 if($family.MinVersion -ne '10.0.15063.0'){throw 'Minimum OS changed'}
 if([Version]$manifest.Package.Identity.Version -ge [Version]'1.7.0.0'){
  $cap=$manifest.SelectSingleNode('//*[local-name()="Capability" and @Name="backgroundMediaPlayback"]')
  if(!$cap -or $cap.NamespaceURI -ne 'http://schemas.microsoft.com/appx/manifest/uap/windows10/3'){throw 'Background media capability missing'}
  if(!$archive.GetEntry('Assets/CacheUsageConfirmation.md')){throw 'Cache information document missing'}
 }
 if([Version]$manifest.Package.Identity.Version -ge [Version]'1.7.1.0'){
  $tile=$manifest.SelectSingleNode('//*[local-name()="DefaultTile"]')
  if(!$tile -or $tile.Wide310x150Logo -ne 'Assets\Wide310x150Logo.png'){throw 'Wide tile manifest declaration missing'}
  if(!$archive.GetEntry('Assets/Wide310x150Logo.scale-100.png')){throw 'Wide tile asset missing'}
 }
 if([Version]$manifest.Package.Identity.Version -ge [Version]'1.8.0.0'){
  if(!$manifest.SelectSingleNode('//*[local-name()="Protocol" and @Name="hohoema"]')){throw 'Video protocol registration missing'}
  $hosts=@($manifest.SelectNodes('//*[local-name()="AppUriHandler"]/*[local-name()="Host"]')|ForEach-Object{$_.Name})
  foreach($hostName in @('www.nicovideo.jp','nicovideo.jp','sp.nicovideo.jp','nico.ms','www.nico.ms')){
   if($hostName -notin $hosts){throw "Video host registration missing: $hostName"}
  }
 }
 Write-Output ('APPX audit passed: identity='+$manifest.Package.Identity.Name+' version='+$manifest.Package.Identity.Version+' ARM32, signed, minOS=15063, integrated entry point, removed feature artifacts absent')
} finally {$archive.Dispose()}
