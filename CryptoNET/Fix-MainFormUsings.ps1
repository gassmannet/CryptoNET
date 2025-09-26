# Fix-MainFormUsings.ps1
$projectPath = "C:\Users\tsteg\source\repos\CryptoNET\CryptoNET"   # <-- adapte si nécessaire
$targetFile = Join-Path $projectPath "MainForm.cs"

if (-not (Test-Path $targetFile)) {
    Write-Error "Fichier MainForm.cs introuvable à : $targetFile"
    exit 1
}

# Backup
Copy-Item $targetFile "$targetFile.bak" -Force
Write-Host "Backup créé : $targetFile.bak"

# Read file and remove existing LiveCharts/Skia using lines
$content = Get-Content $targetFile -Raw

# Remove any using lines that reference LiveCharts* or SkiaSharp*
$content = $content -replace '(?m)^\s*using\s+(LiveChartsCore|LiveCharts|LiveChartsCore\.SkiaSharpView|LiveChartsCore\.SkiaSharpView\.WinForms|LiveChartsCore\.SkiaSharpView\.Painting|SkiaSharp).*?;\r?\n', ''

# Prepare canonical header
$header = @"
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Media;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.WinForms;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;
"@

# Write back
$newContent = $header + "`r`n" + $content
Set-Content -Path $targetFile -Value $newContent -Encoding UTF8

Write-Host "? MainForm.cs mis à jour : en-tête LiveCharts/Skia corrigé. Backup : MainForm.cs.bak"
