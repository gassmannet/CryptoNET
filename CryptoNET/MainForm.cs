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

namespace CryptoNET
{
    public partial class MainForm : Form
    {
        private readonly HttpClient _http = new HttpClient();
        private readonly System.Windows.Forms.Timer _pollTimer = new System.Windows.Forms.Timer();

        // UI controls
        private ListView _lv = null!;
        private TextBox _tbAdd = null!;
        private Button _btnAdd = null!;
        private Button _btnRemove = null!;
        private NumericUpDown _nudInterval = null!;
        private Button _btnRefresh = null!;
        private TextBox _tbAlertCoin = null!;
        private NumericUpDown _nudAlertValue = null!;
        private Button _btnSetAlert = null!;
        private Button _btnOpenAlerts = null!;
        private Button _btnThemeToggle = null!;
        private LiveChartsCore.SkiaSharpView.WinForms.CartesianChart _chart = null!;
        private CheckedListBox _chkLegend = null!; // clickable legend

        // Data
        private readonly List<string> _trackedIds = new() { "bitcoin", "ethereum", "cardano" };
        private readonly Dictionary<string, ObservableCollection<DateTimePoint>> _history = new();
        // alerts: coin -> (threshold, above?, audible?, visual?)
        private readonly Dictionary<string, (decimal threshold, bool above, bool audible, bool visual)> _alerts = new();
        // visibility per series (legend)
        private readonly Dictionary<string, bool> _seriesVisibility = new();

        // theme
        private bool _darkTheme = false;

        public MainForm()
        {
            InitializeComponent();
            SetupUi();

            _pollTimer.Interval = 60_000; // 60s
            _pollTimer.Tick += async (_, __) => await PollPrices();
            _pollTimer.Start();

            // initial poll
            _ = PollPrices();
        }

        private void SetupUi()
        {
            Text = "CryptoMonitor - LiveChartsCore (Skia)";
            StartPosition = FormStartPosition.CenterScreen;
            Width = 1200;
            Height = 760;

            // ListView (top)
            _lv = new ListView
            {
                Dock = DockStyle.Top,
                Height = 200,
                View = View.Details,
                FullRowSelect = true
            };
            _lv.Columns.Add("Coin", 150);
            _lv.Columns.Add("Prix (USD)", 120);
            _lv.Columns.Add("Prix (EUR)", 120);
            _lv.Columns.Add("Dernière Maj", 260);
            _lv.Columns.Add("Notes", 200);
            Controls.Add(_lv);

            // Control panel
            var panel = new Panel { Dock = DockStyle.Top, Height = 80, Padding = new Padding(8) };

            _tbAdd = new TextBox { Left = 8, Top = 8, Width = 220, PlaceholderText = "id coin ex: bitcoin" };
            _btnAdd = new Button { Left = 236, Top = 6, Width = 90, Text = "Ajouter" };
            _btnAdd.Click += (_, __) => { AddCoin(_tbAdd.Text.Trim().ToLower()); _tbAdd.Text = ""; };

            _btnRemove = new Button { Left = 336, Top = 6, Width = 140, Text = "Retirer sélection" };
            _btnRemove.Click += (_, __) => RemoveSelected();

            _nudInterval = new NumericUpDown { Left = 488, Top = 6, Width = 80, Minimum = 5, Maximum = 3600, Value = 60 };
            _nudInterval.ValueChanged += (_, __) => _pollTimer.Interval = (int)_nudInterval.Value * 1000;
            var lblInterval = new Label { Left = 576, Top = 10, Text = "Intervalle (s)", AutoSize = true };

            _btnRefresh = new Button { Left = 680, Top = 6, Width = 90, Text = "Refresh" };
            _btnRefresh.Click += async (_, __) => await PollPrices();

            _tbAlertCoin = new TextBox { Left = 8, Top = 40, Width = 140, PlaceholderText = "coin id" };
            _nudAlertValue = new NumericUpDown { Left = 156, Top = 40, Width = 140, DecimalPlaces = 2, Maximum = 2_000_000 };
            _btnSetAlert = new Button { Left = 308, Top = 38, Width = 120, Text = "Set Alert (↑)" };
            _btnSetAlert.Click += (_, __) => SetAlert(_tbAlertCoin.Text.Trim().ToLower(), _nudAlertValue.Value, above: true, visual: true, audible: true);

            _btnOpenAlerts = new Button { Left = 436, Top = 38, Width = 120, Text = "Open Alerts" };
            _btnOpenAlerts.Click += (_, __) => OpenAlertsWindow();

            _btnThemeToggle = new Button { Left = 564, Top = 38, Width = 120, Text = "Toggle Theme" };
            _btnThemeToggle.Click += (_, __) => ToggleTheme();

            panel.Controls.AddRange(new Control[] {
                _tbAdd, _btnAdd, _btnRemove, _nudInterval, lblInterval, _btnRefresh,
                _tbAlertCoin, _nudAlertValue, _btnSetAlert, _btnOpenAlerts, _btnThemeToggle
            });

            Controls.Add(panel);

            // Left panel: clickable legend (checked list box)
            var leftPanel = new Panel { Dock = DockStyle.Left, Width = 180 };
            _chkLegend = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true };
            // ItemCheck is fired BEFORE the state changes - use BeginInvoke to read the new checked state
            _chkLegend.ItemCheck += (s, e) =>
            {
                this.BeginInvoke(new Action(() =>
                {
                    var id = (string)_chkLegend.Items[e.Index];
                    var isChecked = _chkLegend.GetItemChecked(e.Index);
                    _seriesVisibility[id] = isChecked;
                    UpdateChart();
                }));
            };
            leftPanel.Controls.Add(_chkLegend);
            Controls.Add(leftPanel);

            // Chart area (center)
            _chart = new LiveChartsCore.SkiaSharpView.WinForms.CartesianChart
            {
                Dock = DockStyle.Fill,
                // Series will be updated by UpdateChart()
            };

            // axis formatting: we use OADate double as X (DateTime.ToOADate)
            _chart.XAxes = new Axis[]
            {
                new Axis
                {
                    Name = "Time",
                    Labeler = value => DateTime.FromOADate(value).ToString("HH:mm"),
                    LabelsRotation = 0,
                    SeparatorsPaint = new SolidColorPaint(SKColors.LightGray) { StrokeThickness = 1 }
                }
            };
            _chart.YAxes = new Axis[]
            {
                new Axis
                {
                    Name = "Price USD",
                    Labeler = value => value.ToString("0.00"),
                    SeparatorsPaint = new SolidColorPaint(SKColors.LightGray) { StrokeThickness = 1 }
                }
            };

            Controls.Add(_chart);

            // initialize history and legend visibility
            foreach (var id in _trackedIds)
            {
                if (!_history.ContainsKey(id)) _history[id] = new ObservableCollection<DateTimePoint>();
                _seriesVisibility[id] = true;
                _chkLegend.Items.Add(id, true);
            }

            UpdateListView();
            ApplyTheme();
        }

        private void AddCoin(string coin)
        {
            if (string.IsNullOrWhiteSpace(coin)) return;
            if (_trackedIds.Contains(coin)) return;
            _trackedIds.Add(coin);
            if (!_history.ContainsKey(coin)) _history[coin] = new ObservableCollection<DateTimePoint>();
            _seriesVisibility[coin] = true;
            _chkLegend.Items.Add(coin, true);
            UpdateListView();
            _ = PollPrices();
        }

        private void RemoveSelected()
        {
            var toRemove = _lv.SelectedItems.Cast<ListViewItem>().Select(it => it.Text).ToList();
            foreach (var id in toRemove)
            {
                _trackedIds.Remove(id);
                _history.Remove(id);
                _seriesVisibility.Remove(id);
                // remove from legend listbox
                for (int i = _chkLegend.Items.Count - 1; i >= 0; i--)
                {
                    if ((string)_chkLegend.Items[i] == id) _chkLegend.Items.RemoveAt(i);
                }
            }
            UpdateListView();
            UpdateChart();
        }

        private void UpdateListView()
        {
            _lv.Items.Clear();
            foreach (var id in _trackedIds)
            {
                if (!_history.ContainsKey(id)) _history[id] = new ObservableCollection<DateTimePoint>();
                var item = new ListViewItem(new[] { id, "—", "—", "—", "—" });
                _lv.Items.Add(item);
            }
        }

        private async Task PollPrices()
        {
            if (_trackedIds.Count == 0) return;

            try
            {
                var ids = string.Join(',', _trackedIds);
                var url = $"https://api.coingecko.com/api/v3/simple/price?ids={ids}&vs_currencies=usd,eur&include_last_updated_at=true";
                using var resp = await _http.GetAsync(url);
                resp.EnsureSuccessStatusCode();
                var json = await resp.Content.ReadAsStringAsync();
                using var doc = JsonDocument.Parse(json);

                foreach (ListViewItem item in _lv.Items)
                {
                    var id = item.Text;
                    if (!doc.RootElement.TryGetProperty(id, out var el))
                    {
                        item.SubItems[4].Text = "Donnée introuvable";
                        continue;
                    }

                    decimal priceUsd = el.GetProperty("usd").GetDecimal();
                    decimal priceEur = el.TryGetProperty("eur", out var eurEl) ? eurEl.GetDecimal() : 0m;

                    string last = "—";
                    if (el.TryGetProperty("last_updated_at", out var lu))
                    {
                        var unix = lu.GetInt64();
                        var dt = DateTimeOffset.FromUnixTimeSeconds(unix).LocalDateTime;
                        last = dt.ToString("yyyy-MM-dd HH:mm:ss");
                    }

                    item.SubItems[1].Text = priceUsd.ToString("0.00");
                    item.SubItems[2].Text = priceEur.ToString("0.00");
                    item.SubItems[3].Text = last;
                    item.SubItems[4].Text = "OK";

                    // update history for chart (DateTimePoint uses DateTime)
                    if (!_history.ContainsKey(id)) _history[id] = new ObservableCollection<DateTimePoint>();
                    var col = _history[id];
                    col.Add(new DateTimePoint(DateTime.Now, (double)priceUsd));
                    // remove older than 24 hours
                    while (col.Count > 0 && col[0].DateTime < DateTime.Now.AddHours(-24)) col.RemoveAt(0);

                    // trend coloring will be done when building series
                }

                UpdateChart();
                CheckAlertsAndNotify();
            }
            catch (Exception ex)
            {
                foreach (ListViewItem it in _lv.Items) it.SubItems[4].Text = "Erreur: " + ex.Message;
            }
        }

        private void UpdateChart()
        {
            var seriesList = new List<ISeries>();

            // X axis window: last 24h
            if (_chart.XAxes != null && _chart.XAxes.Length > 0)
            {
                _chart.XAxes[0].MinLimit = DateTime.Now.AddHours(-24).ToOADate();
                _chart.XAxes[0].MaxLimit = DateTime.Now.ToOADate();
            }

            foreach (var id in _trackedIds)
            {
                if (!_seriesVisibility.TryGetValue(id, out var visible)) visible = true;
                if (!visible) continue; // skip invisible series

                var values = _history.ContainsKey(id) ? _history[id] : new ObservableCollection<DateTimePoint>();

                // compute trend: compare last two points if available
                int trend = 0;
                if (values.Count >= 2)
                {
                    var last = values[values.Count - 1].Value ?? 0;
                    var prev = values[values.Count - 2].Value ?? 0;
                    trend = last > prev ? 1 : (last < prev ? -1 : 0);
                }

                SKColor stroke = trend >= 0 ? SKColors.Green : SKColors.Red;
                SKColor fill = trend >= 0 ? new SKColor(0, 200, 0, 60) : new SKColor(200, 0, 0, 60);

                var ls = new LiveChartsCore.SkiaSharpView.LineSeries<DateTimePoint>
                {
                    Values = values,
                    // Fill under the line
                    Fill = new SolidColorPaint(fill),
                    Stroke = new SolidColorPaint(stroke, 2),
                    GeometrySize = 6,
                    GeometryFill = new SolidColorPaint(stroke),
                    GeometryStroke = new SolidColorPaint(stroke),
                    Name = id,
                    LineSmoothness = 0
                };

                seriesList.Add(ls);
            }

            _chart.Series = seriesList;
            _chart.Refresh();
        }

        private void SetAlert(string coin, decimal threshold, bool above = true, bool visual = true, bool audible = false)
        {
            if (string.IsNullOrWhiteSpace(coin)) return;
            _alerts[coin] = (threshold, above, audible, visual);
            MessageBox.Show($"Alerte définie : {coin} {(above ? "≥" : "≤")} {threshold} USD (visuelle:{visual} audible:{audible})");
        }

        private void OpenAlertsWindow()
        {
            var f = new AlertForm1(_alerts);
            f.AlertTriggered += (s, e) =>
            {
                // focus selected coin in main window
                if (_trackedIds.Contains(e.Coin))
                {
                    var item = _lv.Items.Cast<ListViewItem>().FirstOrDefault(it => it.Text == e.Coin);
                    if (item != null) { item.Selected = true; item.EnsureVisible(); }
                }
            };
            f.Show();
        }

        private void CheckAlertsAndNotify()
        {
            var triggered = new List<(string coin, decimal price, decimal threshold, bool aboveFlag)>();

            foreach (var kv in _alerts)
            {
                var coin = kv.Key;
                var threshold = kv.Value.threshold;
                var above = kv.Value.above;
                var visual = kv.Value.visual;
                var audible = kv.Value.audible;

                double latest = double.NaN;
                if (_history.ContainsKey(coin) && _history[coin].Count > 0) latest = _history[coin][_history[coin].Count - 1].Value ?? double.NaN;
                else
                {
                    var item = _lv.Items.Cast<ListViewItem>().FirstOrDefault(it => it.Text == coin);
                    if (item != null && decimal.TryParse(item.SubItems[1].Text, out var p)) latest = (double)p;
                }

                if (!double.IsNaN(latest))
                {
                    if (above && latest >= (double)threshold) triggered.Add((coin, (decimal)latest, threshold, true));
                    if (!above && latest <= (double)threshold) triggered.Add((coin, (decimal)latest, threshold, false));
                }
            }

            if (triggered.Count > 0)
            {
                // open AlertForm with triggered list
                var f = new AlertForm1(_alerts, triggered);
                // audible: if any triggered has audible flag -> play sound once
                if (triggered.Any(t => _alerts.ContainsKey(t.coin) && _alerts[t.coin].audible))
                {
                    try { SystemSounds.Exclamation.Play(); } catch { }
                }
                f.Show();

                // remove one-shot alerts that triggered
                foreach (var t in triggered)
                {
                    if (_alerts.ContainsKey(t.coin)) _alerts.Remove(t.coin);
                }
            }
        }

        private void ToggleTheme()
        {
            _darkTheme = !_darkTheme;
            ApplyTheme();
            UpdateChart();
        }

        private void ApplyTheme()
        {
            if (_darkTheme)
            {
                BackColor = System.Drawing.Color.FromArgb(30, 30, 30);
                ForeColor = System.Drawing.Color.White;
                _lv.BackColor = System.Drawing.Color.FromArgb(45, 45, 45);
                _lv.ForeColor = System.Drawing.Color.White;
                // chart axis paints
                _chart.XAxes = new Axis[]
                {
                    new Axis
                    {
                        Name = "Time",
                        Labeler = value => DateTime.FromOADate(value).ToString("HH:mm"),
                        LabelsPaint = new SolidColorPaint(SKColors.LightGray),
                        SeparatorsPaint = new SolidColorPaint(SKColors.DarkGray)
                    }
                };
                _chart.YAxes = new Axis[]
                {
                    new Axis
                    {
                        Name = "Price",
                        Labeler = value => value.ToString("0.00"),
                        LabelsPaint = new SolidColorPaint(SKColors.LightGray),
                        SeparatorsPaint = new SolidColorPaint(SKColors.DarkGray)
                    }
                };
            }
            else
            {
                BackColor = System.Drawing.Color.WhiteSmoke;
                ForeColor = System.Drawing.Color.Black;
                _lv.BackColor = System.Drawing.Color.White;
                _lv.ForeColor = System.Drawing.Color.Black;
                _chart.XAxes = new Axis[]
                {
                    new Axis
                    {
                        Name = "Time",
                        Labeler = value => DateTime.FromOADate(value).ToString("HH:mm"),
                        LabelsPaint = new SolidColorPaint(SKColors.Black),
                        SeparatorsPaint = new SolidColorPaint(SKColors.LightGray)
                    }
                };
                _chart.YAxes = new Axis[]
                {
                    new Axis
                    {
                        Name = "Price",
                        Labeler = value => value.ToString("0.00"),
                        LabelsPaint = new SolidColorPaint(SKColors.Black),
                        SeparatorsPaint = new SolidColorPaint(SKColors.LightGray)
                    }
                };
            }
        }

        // InitializeComponent placeholder: UI is built in code
        private void InitializeComponent() { }
    }
}
