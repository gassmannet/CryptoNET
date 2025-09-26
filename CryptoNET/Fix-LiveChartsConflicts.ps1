# Fix-LiveChartsConflicts.ps1
# Combine la correction des using LiveChartsCore + suppression de Charting + rapport détaillé

$projectPath = "C:\Users\tsteg\source\repos\CryptoNET\CryptoNET"
$report = @()

Write-Host "?? Analyse des fichiers .cs dans $projectPath ..." -ForegroundColor Cyan
$files = Get-ChildItem -Path $projectPath -Recurse -Include *.cs

foreach ($file in $files) {
    $originalContent = Get-Content $file.FullName
    $modifiedContent = $originalContent
    $changes = @()

    # Supprimer l'ancien namespace Charting
    if ($modifiedContent -match "using System\.Windows\.Forms\.DataVisualization\.Charting;") {
        $modifiedContent = $modifiedContent | ForEach-Object {
            if ($_ -match "using System\.Windows\.Forms\.DataVisualization\.Charting;") {
                ""
            } else {
                $_
            }
        }
        $changes += "Supprimé : using System.Windows.Forms.DataVisualization.Charting;"
    }

    # Corriger les usings LiveCharts
    if ($modifiedContent -match "using LiveCharts;") {
        $modifiedContent = $modifiedContent -replace "using LiveCharts;", "using LiveChartsCore;"
        $changes += "Corrigé : using LiveCharts; ? using LiveChartsCore;"
    }
    if ($modifiedContent -match "using LiveCharts\.WinForms;") {
        $modifiedContent = $modifiedContent -replace "using LiveCharts\.WinForms;", "using LiveChartsCore.SkiaSharpView.WinForms;"
        $changes += "Corrigé : using LiveCharts.WinForms; ? using LiveChartsCore.SkiaSharpView.WinForms;"
    }
    if ($modifiedContent -match "using LiveCharts\.Wpf;") {
        $modifiedContent = $modifiedContent -replace "using LiveCharts\.Wpf;", "using LiveChartsCore.SkiaSharpView;"
        $changes += "Corrigé : using LiveCharts.Wpf; ? using LiveChartsCore.SkiaSharpView;"
    }

    # Sauvegarde seulement si modifié
    if (-not ($modifiedContent -eq $originalContent)) {
        Set-Content -Path $file.FullName -Value $modifiedContent -Encoding UTF8
        $report += [PSCustomObject]@{
            Fichier  = $file.Name
            Modifs   = ($changes -join " | ")
        }
        Write-Host "? Usings corrigés dans $($file.Name)" -ForegroundColor Green
    }
}

Write-Host "`n?? Rapport des fichiers modifiés :" -ForegroundColor Yellow
$report | Format-Table -AutoSize

Write-Host "`n? Correction terminée !" -ForegroundColor Yellow
