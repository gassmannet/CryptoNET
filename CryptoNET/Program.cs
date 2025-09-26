using LiveChartsCore.SkiaSharpView.WinForms;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore;
// Projet: CryptoMonitor (Windows - WinForms)
// Version améliorée selon demandes utilisateur


// ======================================================
// File: Program.cs
// ======================================================
using System;
using System.Windows.Forms;
using CryptoNET;



namespace CryptoNET
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            Application.SetHighDpiMode(HighDpiMode.SystemAware);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
