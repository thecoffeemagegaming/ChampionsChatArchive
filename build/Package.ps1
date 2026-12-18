$ErrorActionPreference="Stop"
$meta=Import-PowerShellDataFile ./Version.psd1
$base=(Get-Location).Path
$msi=Join-Path $base ("work\archive"+[guid]::NewGuid().ToString("N")+".msi")
$src=Join-Path $base 'out\ChampionsArchive.exe'
$cab=Join-Path $base 'work\archive.cab'
Copy-Item $src work\ArchiveBinary -Force
makecab.exe /D CompressionType=MSZIP work\ArchiveBinary $cab | Out-Null
if($LASTEXITCODE){throw 'cab'}
$wi=New-Object -ComObject WindowsInstaller.Installer
$db=$wi.OpenDatabase($msi,3)
function RunSql([string]$sql){
 try{$v=$db.OpenView($sql);$v.Execute();$v.Close()}catch{Write-Output $sql;throw}
}
function Table([string]$name,[string]$def,[string]$key){
 $cols=$def.Split(',') | ForEach-Object {$c=$_.Trim().Split(' ',2);'~~'+$c[0]+'~~ '+$c[1]}
 RunSql ("CREATE TABLE ~~${name}~~ (".Replace('~~ (','~~ (')+($cols -join ',')+' PRIMARY KEY ~~'+$key+'~~)').Replace('~~',([string][char]96))
}
function Row([string]$table,[array]$values){
 $v=$db.OpenView(('SELECT * FROM ~~'+$table+'~~').Replace('~~',([string][char]96)))
 $v.Execute()
 $rec=$wi.CreateRecord($values.Count)
 for($i=0;$i -lt $values.Count;$i++){
 $val=$values[$i]
 if($null -eq $val){continue}
 if($val -is [int]){$rec.IntegerData($i+1)=$val}
 elseif($val -is [IO.FileInfo]){$rec.SetStream($i+1,$val.FullName)}
 else{$rec.StringData($i+1)=[string]$val}
 }
 try{$v.Modify(1,$rec)}catch{Write-Output "$table $values";throw};$v.Close()
}
Table Property 'Property CHAR(72) NOT NULL,Value CHAR(0) NOT NULL' Property
Table Directory 'Directory CHAR(72) NOT NULL,Directory_Parent CHAR(72),DefaultDir CHAR(255) NOT NULL' Directory
Table Component 'Component CHAR(72) NOT NULL,ComponentId CHAR(38),Directory_ CHAR(72) NOT NULL,Attributes SHORT NOT NULL,Condition CHAR(255),KeyPath CHAR(72)' Component
Table Feature 'Feature CHAR(38) NOT NULL,Feature_Parent CHAR(38),Title CHAR(64),Description CHAR(255),Display SHORT,Level SHORT NOT NULL,Directory_ CHAR(72),Attributes SHORT NOT NULL' Feature
Table FeatureComponents 'Feature_ CHAR(38) NOT NULL,Component_ CHAR(72) NOT NULL' 'Feature_~~,~~Component_'
Table CreateFolder 'Directory_ CHAR(72) NOT NULL,Component_ CHAR(72) NOT NULL' 'Directory_~~,~~Component_'
Table File 'File CHAR(72) NOT NULL,Component_ CHAR(72) NOT NULL,FileName CHAR(255) NOT NULL,FileSize LONG NOT NULL,Version CHAR(72),Language CHAR(20),Attributes SHORT,Sequence SHORT NOT NULL' File
Table Media 'DiskId SHORT NOT NULL,LastSequence LONG NOT NULL,DiskPrompt CHAR(64),Cabinet CHAR(255),VolumeLabel CHAR(32),Source CHAR(72)' DiskId
Table Shortcut 'Shortcut CHAR(72) NOT NULL,Directory_ CHAR(72) NOT NULL,Name CHAR(128) NOT NULL,Component_ CHAR(72) NOT NULL,Target CHAR(72) NOT NULL,Arguments CHAR(255),Description CHAR(255),Hotkey SHORT,Icon_ CHAR(72),IconIndex SHORT,ShowCmd SHORT,WkDir CHAR(72)' Shortcut
Table Icon 'Name CHAR(72) NOT NULL,Data OBJECT NOT NULL' Name
Table Registry 'Registry CHAR(72) NOT NULL,Root SHORT NOT NULL,Key CHAR(255) NOT NULL,Name CHAR(255),Value CHAR(0),Component_ CHAR(72) NOT NULL' Registry
Table AdminExecuteSequence 'Action CHAR(72) NOT NULL,Condition CHAR(255),Sequence SHORT' Action
Table InstallExecuteSequence 'Action CHAR(72) NOT NULL,Condition CHAR(255),Sequence SHORT' Action
Table Upgrade 'UpgradeCode CHAR(38) NOT NULL,VersionMin CHAR(20),VersionMax CHAR(20),Language CHAR(255),Attributes LONG NOT NULL,Remove CHAR(255),ActionProperty CHAR(72) NOT NULL' UpgradeCode
Row Upgrade @('{6EC23756-C258-4864-89BC-67C47B14621F}',$null,$meta.Version,$null,1,$null,'OLDARCHIVE')
$props=@{SecureCustomProperties='OLDARCHIVE';ProductCode=$meta.ProductCode;UpgradeCode='{6EC23756-C258-4864-89BC-67C47B14621F}';ProductName='Champions Chat Archive';ProductVersion=$meta.Version;ProductLanguage='1033';Manufacturer='Champions Chat Archive';ARPPIcon='Archive.ico';ARPNOMODIFY='1';INSTALLLEVEL='1'}
$props.Remove('ARPPIcon');$props.ARPPRODUCTICON='Archive.ico'
foreach($p in $props.GetEnumerator()){Row Property @($p.Key,$p.Value)}
Row Directory @('TARGETDIR',$null,'SourceDir')
Row Directory @('LocalAppDataFolder','TARGETDIR','.')
Row Directory @('ARCHIVEDATA','LocalAppDataFolder','CHAMPARC|Champions Chat Archive')
Row Directory @('LOGDIRECTORY','ARCHIVEDATA','Logs')
Row Directory @('ProgramsUser','LocalAppDataFolder','Programs')
Row Directory @('INSTALLDIR','ProgramsUser','CHAMPARC|Champions Chat Archive')
Row Directory @('ProgramMenuFolder','TARGETDIR','.')
Row Component @('App','{9169D636-8B1D-4526-A092-4D6512FFDE0D}','INSTALLDIR',4,$null,'InstallPath')
Row Registry @('InstallPath',1,'Software\ChampionsChatArchive','InstallPath','[INSTALLDIR]','App')
Row Feature @('Archive',$null,'Champions Chat Archive',$null,1,1,'INSTALLDIR',0)
Row FeatureComponents @('Archive','App')
Row Component @('LocalLogs','{2760FC90-87A7-466D-B631-DCCEFEC75888}','LOGDIRECTORY',4,$null,'LogsPath')
Row Registry @('LogsPath',1,'Software\ChampionsChatArchive','LogsPath','[LOGDIRECTORY]','LocalLogs')
Row FeatureComponents @('Archive','LocalLogs')
Row CreateFolder @('LOGDIRECTORY','LocalLogs')
Row File @('ArchiveBinary','App','CHAMPARC.EXE|ChampionsArchive.exe',[int](Get-Item $src).Length,$null,$null,512,1)
Row Media @(1,1,$null,'#archive.cab',$null,$null)
Row Icon @('Archive.ico',(Get-Item 'src\Archive.ico'))
Row Shortcut @('StartMenu','ProgramMenuFolder','CHAMPARC|Champions Chat Archive','App','[#ArchiveBinary]',$null,'Open and filter Champions Online chat logs',$null,'Archive.ico',0,1,'INSTALLDIR')
$n=100
foreach($a in "CostInitialize FileCost CostFinalize InstallValidate InstallInitialize InstallAdminPackage InstallFiles InstallFinalize".Split(" ")){Row AdminExecuteSequence @($a,$null,$n);$n+=100}
$actions='FindRelatedProducts CostInitialize FileCost CostFinalize InstallValidate InstallInitialize RemoveExistingProducts ProcessComponents UnpublishFeatures RemoveRegistryValues RemoveShortcuts RemoveFiles RemoveFolders CreateFolders InstallFiles CreateShortcuts WriteRegistryValues RegisterUser RegisterProduct PublishFeatures PublishProduct InstallFinalize'.Split(' ')
$n=100
foreach($a in $actions){Row InstallExecuteSequence @($a,$null,$n);$n+=100}
$v=$db.OpenView('INSERT INTO ~~ _Streams~~ (~~Name~~,~~Data~~) VALUES (?,?)'.Replace('~~ _','~~_').Replace('~~',([string][char]96)))
$r=$wi.CreateRecord(2);$r.StringData(1)='archive.cab';$r.SetStream(2,$cab);$v.Execute($r);$v.Close()
$summary=$db.SummaryInformation(15)
$summary.Property(1)=1252;$summary.Property(2)='Installation Database';$summary.Property(3)='Champions Chat Archive';$summary.Property(4)='Champions Chat Archive';$summary.Property(7)='Intel;1033';$summary.Property(9)=[guid]::NewGuid().ToString("B").ToUpper();$summary.Property(14)=500;$summary.Property(15)=10;$summary.Property(18)='Champions Chat Archive Setup';$summary.Persist();$db.Commit()
$msi | Set-Content work\packagepath.txt

