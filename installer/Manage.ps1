param([ValidateSet('Menu','Install','Disable','Enable','Uninstall')][string]$Action='Menu')
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
$product='LT.SprinklerClearance2020'
$root=Join-Path $env:APPDATA 'Autodesk\Revit\Addins\2020'
$folder=Join-Path $root $product
$manifest=Join-Path $root ($product+'.addin')
$disabled=Join-Path $root ($product+'.addin.disabled')
function Inform([string]$text){[System.Windows.Forms.MessageBox]::Show($text,'上喷板底距离工具') | Out-Null}
function Run-Action([string]$choice){
 try {
  if(Get-Process Revit -ErrorAction SilentlyContinue){Inform '请先关闭所有 Revit，再安装、禁用、恢复或卸载。';return}
  switch($choice){
   'Install' {
    $source=Join-Path $PSScriptRoot ($product+'.dll')
    if(!(Test-Path -LiteralPath $source)){throw '安装文件缺失，请重新解压完整安装包。'}
    if([IO.Path]::GetFullPath($PSScriptRoot).TrimEnd('\') -eq [IO.Path]::GetFullPath($folder).TrimEnd('\')){throw '请从解压后的安装包运行安装。'}
    New-Item -ItemType Directory -Force -Path $folder | Out-Null
    foreach($name in @(($product+'.dll'),'Manage.ps1','使用说明.md')){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $name) -Destination (Join-Path $folder $name) -Force}
    $assembly=[System.Security.SecurityElement]::Escape((Join-Path $folder ($product+'.dll')))
    $xml="<?xml version=`"1.0`" encoding=`"utf-8`"?><RevitAddIns><AddIn Type=`"Application`"><Name>LT Sprinkler Clearance 2020</Name><Assembly>$assembly</Assembly><AddInId>AF76214C-8501-42C2-9E9D-713FC2B77E46</AddInId><FullClassName>LT.SprinklerClearance2020.App</FullClassName><VendorId>LTSC</VendorId><VendorDescription>Sprinkler clearance utility</VendorDescription></AddIn></RevitAddIns>"
    [IO.File]::WriteAllText($manifest,$xml,(New-Object Text.UTF8Encoding($true)))
    if(Test-Path -LiteralPath $disabled){Remove-Item -LiteralPath $disabled}
    Inform '安装完成。启动 Revit 2020，在“附加模块”中查找“喷头板底距离”。首次加载如提示发布者未知，请核对安装来源。'
   }
   'Disable' {if(Test-Path -LiteralPath $manifest){Move-Item -LiteralPath $manifest -Destination $disabled -Force};Inform '已禁用。下次启动 Revit 2020 不会加载本插件。'}
   'Enable' {if(Test-Path -LiteralPath $disabled){Move-Item -LiteralPath $disabled -Destination $manifest -Force};Inform '已恢复。若尚未安装，请先安装。'}
   'Uninstall' {
    $resolved=[IO.Path]::GetFullPath($folder).TrimEnd('\')
    $expected=[IO.Path]::GetFullPath((Join-Path $root 'LT.SprinklerClearance2020')).TrimEnd('\')
    if($resolved -ne $expected){throw '卸载路径检查失败。'}
    foreach($file in @($manifest,$disabled)){if(Test-Path -LiteralPath $file){Remove-Item -LiteralPath $file}}
    foreach($name in @(($product+'.dll'),'使用说明.md','Manage.ps1')){
     $target=Join-Path $resolved $name
     if(Test-Path -LiteralPath $target){Remove-Item -LiteralPath $target}
    }
    if((Test-Path -LiteralPath $resolved) -and @(Get-ChildItem -LiteralPath $resolved -Force).Count -eq 0){Remove-Item -LiteralPath $resolved}
    Inform '插件已卸载。模型中的修改和导出的报告保持不变。其他文件不会被删除。'
   }
  }
 }catch{Inform ('操作失败：'+$_.Exception.Message)}
}
if($Action -ne 'Menu'){Run-Action $Action;exit}
$form=New-Object Windows.Forms.Form
$form.Text='上喷板底距离 — 安装与维护';$form.Width=430;$form.Height=300;$form.StartPosition='CenterScreen'
$panel=New-Object Windows.Forms.FlowLayoutPanel
$panel.Dock='Fill';$panel.FlowDirection='TopDown';$panel.Padding=New-Object Windows.Forms.Padding(20)
$form.Controls.Add($panel)
$label=New-Object Windows.Forms.Label
$label.Text='适用于 Revit 2020。操作前请关闭 Revit。';$label.AutoSize=$true;$panel.Controls.Add($label)
foreach($entry in @(@('安装 / 更新','Install'),@('临时禁用','Disable'),@('恢复加载','Enable'),@('完整卸载','Uninstall'))){
 $button=New-Object Windows.Forms.Button;$button.Text=$entry[0];$button.Tag=$entry[1];$button.Width=350;$button.Height=38
 $button.Add_Click({Run-Action $this.Tag});$panel.Controls.Add($button)
}
[void]$form.ShowDialog()
