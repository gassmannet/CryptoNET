using LiveChartsCore.SkiaSharpView.WinForms;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore;
// AlertForm1.cs - fenêtre d'alertes
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace CryptoNET
{
    public partial class AlertForm1 : Form
    {
        // event when user clicks an alert item
        public event EventHandler<AlertClickedEventArgs>? AlertTriggered;

        private readonly Dictionary<string, (decimal threshold, bool above, bool audible, bool visual)> _alerts;
        public AlertForm1(Dictionary<string, (decimal threshold, bool above, bool audible, bool visual)> alerts,
                          List<(string coin, decimal price, decimal threshold, bool above)>? triggered = null)
        {
            _alerts = alerts;
            InitializeComponent();

            Text = "Alertes";
            Width = 520;
            Height = 320;

            var lv = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
            lv.Columns.Add("Coin", 120);
            lv.Columns.Add("Price", 100);
            lv.Columns.Add("Threshold", 100);
            lv.Columns.Add("Direction", 80);
            lv.Columns.Add("Action", 100);

            if (triggered != null && triggered.Count > 0)
            {
                foreach (var t in triggered)
                {
                    var it = new ListViewItem(new[] { t.coin, t.price.ToString("0.00"), t.threshold.ToString("0.00"), t.above ? "Up" : "Down", "Acknowledge" });
                    lv.Items.Add(it);
                }
            }
            else
            {
                foreach (var kv in _alerts)
                {
                    var a = kv.Value;
                    var it = new ListViewItem(new[] { kv.Key, "-", a.threshold.ToString("0.00"), a.above ? "Up" : "Down", "Remove" });
                    lv.Items.Add(it);
                }
            }

            lv.DoubleClick += (s, e) =>
            {
                if (lv.SelectedItems.Count == 0) return;
                var coin = lv.SelectedItems[0].Text;
                AlertTriggered?.Invoke(this, new AlertClickedEventArgs { Coin = coin });
                Close();
            };

            Controls.Add(lv);
        }
    }

    public class AlertClickedEventArgs : EventArgs
    {
        public string Coin { get; set; } = string.Empty;
    }
}
