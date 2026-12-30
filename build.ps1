#Requires -Version 7.0
[CmdletBinding(DefaultParameterSetName='Build')]
param(
    [Parameter(ParameterSetName='Build')]
    [string]$Output = (Join-Path $PSScriptRoot '拾光.exe'),
    [Parameter(ParameterSetName='Test',Mandatory)]
    [switch]$Test,
    [Parameter(ParameterSetName='Test')]
    [switch]$UseLocalLibrary,
    [Parameter(ParameterSetName='Test')]
    [switch]$KeepTestFiles
)
$ErrorActionPreference='Stop'
if (-not $IsWindows) {throw '拾光需要 Windows x64 和 .NET Framework WPF。'}
$fw=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$compiler=Join-Path $fw 'csc.exe'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {throw "找不到 .NET Framework 编译器 $compiler"}
$refs='PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Web.Extensions.dll,System.Windows.Forms.dll,System.IO.Compression.dll,System.IO.Compression.FileSystem.dll,System.Xml.Linq.dll'
$sources=@(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs' -File | Sort-Object Name | Select-Object -ExpandProperty FullName)
$target='winexe'
$entry='Viewer'
$created=$false
try {
    if($Test){
        $base=(Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).ProviderPath.TrimEnd('\')
        $name='ShiguangTests-'+[guid]::NewGuid().ToString('N')
        $work=(New-Item -ItemType Directory -Path (Join-Path $base $name)).FullName
        $created=$true
        $sources+=@(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'tests') -Filter '*.cs' -File | Sort-Object Name | Select-Object -ExpandProperty FullName)
        $target='exe'
        $entry='ReviewRunner'
        $Output=Join-Path $work 'Check.exe'
    }
    $brandIcon=Join-Path $PSScriptRoot 'src/Assets/app.ico'
    $brandImage=Join-Path $PSScriptRoot 'src/Assets/app.png'
    if (-not (Test-Path -LiteralPath $brandIcon) -or -not (Test-Path -LiteralPath $brandImage)) {throw '缺少品牌图标资源。'}
    & $compiler /nologo /codepage:65001 /platform:x64 /optimize+ "/win32icon:$brandIcon" "/resource:$brandImage,Shiguang.Brand.Icon" "/main:$entry" "/target:$target" "/out:$Output" "/lib:$fw\WPF" "/r:$refs" $sources
    if($LASTEXITCODE -ne 0){throw '编译失败。'}
    if(-not $Test){Write-Output "构建完成 $Output"; return}

    $modes=@('fixtures','smoke','browse','analysis','warm','review','transfer','brand')
    if($UseLocalLibrary){
        $state=ConvertFrom-Json -InputObject ([IO.File]::ReadAllText((Join-Path $PSScriptRoot '作品库.json')))
        $books=@(foreach($book in $state.Books){
            if(-not (Test-Path -LiteralPath $book.File -PathType Leaf) -or
               -not (Test-Path -LiteralPath $book.Dir -PathType Container)){throw '请先在榜单管理中检查工作簿和素材目录。'}
            @{Name=$book.Name; File=$book.File; Dir=$book.Dir; Sheet=$book.Sheet; Category=$book.Category}
        })
        if($books.Count -eq 0){throw '当前作品库没有可供检查的榜单。'}
        $manifest=ConvertTo-Json -InputObject @{Books=$books;Current=-1} -Depth 5
        [IO.File]::WriteAllText((Join-Path $work 'review.json'),$manifest)
        $modes=@('review')
    }
    foreach($mode in $modes){
        Write-Output "[$mode]"
        $stdout=Join-Path $work "$mode.log"
        $stderr=Join-Path $work "$mode.err"
        $job=Start-Process -FilePath $Output -WorkingDirectory $work -WindowStyle Hidden -PassThru -ArgumentList $mode -RedirectStandardOutput $stdout -RedirectStandardError $stderr
        if(-not $job.WaitForExit(180000)){ $job.Kill(); $job.WaitForExit(); throw "测试超时 $mode" }
        $job.WaitForExit()
        Get-Content -LiteralPath $stdout,$stderr -Encoding utf8
        if($job.ExitCode -ne 0){throw "测试失败 $mode"}
    }
}
finally {
    if($created -and $KeepTestFiles){Write-Output "保留测试目录 $work"}
    elseif($created -and (Test-Path -LiteralPath $work)){
        $folder=Get-Item -LiteralPath $work
        if($folder.Parent.FullName -eq $base -and $folder.Name -eq $name -and
           $folder.Name -match '^ShiguangTests-[0-9a-f]{32}$' -and
           -not ($folder.Attributes -band [IO.FileAttributes]::ReparsePoint)){
            Remove-Item -LiteralPath $folder.FullName -Recurse -Force
        }
    }
}
