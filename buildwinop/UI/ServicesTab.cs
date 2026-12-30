using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using CornSystems;   // shared theme, Dpi, DarkTitleBar and CornScrollBar

namespace Win11Optimizer
{
    public class servicesTab : listTab
    {
        private readonly flatButton _scanBtn;
        private readonly Label _banner = uiHelpers.banner(
            "⚠  Only genuinely optional services are listed. Disabling records the original startup type so Restore puts back exactly what you had.",
            theme.warning);
        private List<managedService> _services = new();
        private readonly List<managedServiceRow> _rows = new();

        public servicesTab() : base("SERVICES", 150)
        {
            _scanBtn = ghost("↺ Rescan", 96, async (s, e) => await scanAsync());
            alignRight((_scanBtn, 0));
            inner.Controls.Add(_banner);
        }

        protected override void onFirstActivate() => _ = scanAsync();

        protected override void reflow()
        {
            if (inner.Width < 10) return;
            _banner.MaximumSize = new Size(inner.Width, 0);   // wrap instead of widening the list
            _banner.Size = _banner.PreferredSize;             // now, not at the next layout: the rows go right below it
            uiHelpers.stackRows(inner, _rows, _banner.Bottom + Dpi.S(12));
        }

        private async Task scanAsync()
        {
            if (!await busy("Scanning services...", async () => _services = await Task.Run(() => servicesManager.loadAll()), _scanBtn)) return;
            setRows(_rows, _services.Select(s => new managedServiceRow(s)), updateSummary);
            updateSummary();
        }

        private void updateSummary()
        {
            var present = _services.Where(s => s.exists).ToList();
            summary.Text = $"{present.Count} services  ·  {present.Count(s => s.isRunning)} running  ·  {present.Count(s => s.isDisabled)} disabled";
        }
    }
}
