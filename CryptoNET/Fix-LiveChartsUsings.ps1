# ==============================
# Fix-LiveChartsUsings.ps1
# ==============================
# Ajoute automatiquement les using manquants pour LiveChartsCore v2
# dans tous les fichiers .cs d’un projet WinForms
# ==============================

$projectPath = "C:\Users\tsteg\source\repos\CryptoNET\CryptoNET"  # <-- adapte si besoin
$files = Get-ChildItem -Path $projectPath -Recurse -Include *.cs

foreach ($file in $files) {
    $content = Get-Content $file.FullName

    $usings = @(
        "using LiveChartsCore;",
        "using LiveChartsCore.SkiaSharpView;",
        "using LiveChartsCore.SkiaSharpView.WinForms;"
    )

    $changed = $false

    foreach ($u in $usings) {
        if ($content -notmatch [regex]::Escape($u)) {
            $content = ,$u + $content
            $changed = $true
        }
    }

    if ($changed) {
        Set-Content -Path $file.FullName -Value $content -Encoding UTF8
        Write-Host "? Usings ajoutés dans $($file.Name)"
    }
}
