$ErrorActionPreference='Stop'
Add-Type -Path "$PSScriptRoot/../src/Models/FittingClassification.cs","$PSScriptRoot/../src/Models/AirTerminalRow.cs","$PSScriptRoot/../src/Models/IfcTerminalSource.cs","$PSScriptRoot/../src/Models/ReplacementTypeOption.cs"
$checks=0
foreach($pair in @(@('Rectangular Medium Radius Bend - Flanged-Standard','Elbow'),@('Rectangular Shoe Branch - Flanged','Tap'),@('Rectangular - Round Transformation - Flanged','Transition'),@('Oval Blank End','Cap'),@('Round Tee','Tee'),@('Branch','Unknown'),@('Elbow Tee','Unknown'),@('Steel pipe','Unknown'),@('Teeple equipment','Unknown'))) {
    if([IFCInfo.FittingClassification]::FromNames([string[]]@($pair[0])) -ne $pair[1]){throw "Wrong source kind: $($pair[0])"};$checks++
}
foreach($pair in @(@('TapAdjustable','Tap'),@('ChannelCableTrayVerticalElbow','Elbow'),@('LadderCableTrayTee','Tee'),@('PipeFlange','Flange'),@('Undefined','Unknown'),@('EndCap','Cap'))) {
    if([IFCInfo.FittingClassification]::PartType($pair[0]) -ne $pair[1]){throw 'Wrong native PartType mapping'};$checks++
}
$row=[IFCInfo.AirTerminalRow]::new();$row.FittingKind='Elbow'
$target=[IFCInfo.ReplacementTypeOption]::new();$target.FittingKind='Cap'
if([IFCInfo.FittingClassification]::Matches($row,$target)){throw 'Elbow matched Cap'};$checks++
$target.FittingKind='Elbow'
if(![IFCInfo.FittingClassification]::Matches($row,$target)){throw 'Elbow failed to match Elbow'};$checks++
$row.FittingKind='Unknown';$target.FittingKind='Unknown'
if([IFCInfo.FittingClassification]::Matches($row,$target)){throw 'Unknown matched Unknown'};$checks++
Write-Output "PASS: $checks fitting classification checks."
