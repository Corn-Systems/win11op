using System;
using System.Collections.Generic;
using System.Drawing;

// Shared Corn Systems palette and fonts. This file is byte-identical across the Corn Systems
// WinForms projects (win11op, CornDownloader, CornWatch, CornTools), like Dpi.cs, DarkTitleBar.cs
// and CornScrollBar.cs. Don't edit it in one repo without copying the change to the others.
//
// The values are the website's css/base.css variables, named in the last column. CornClicker's
// app.py (same words in UPPER_CASE) and CornWatch's Dashboard.html (--kebab-case) repeat them.
namespace CornSystems
{
    public static class theme
    {
        // ── Ground: deep field green ─────────────────────────────────────
        public static readonly Color bg         = Color.FromArgb( 20,  32,  24);  // #142018  --field
        public static readonly Color surface    = Color.FromArgb( 26,  42,  31);  // #1a2a1f  --field-2  sidebar, toolbars, bottom bar
        public static readonly Color surface2   = Color.FromArgb( 34,  54,  41);  // #223629  --field-3  hover / raised
        public static readonly Color card       = Color.FromArgb( 26,  42,  31);  // #1a2a1f  --field-2  tiles, rows
        public static readonly Color cardHover  = Color.FromArgb( 31,  49,  37);  // #1f3125  between --field-2 and --field-3
        public static readonly Color drawer     = Color.FromArgb( 16,  26,  19);  // #101a13  sunken, darker than --field
        public static readonly Color border     = Color.FromArgb( 47,  70,  54);  // #2f4636  --line
        public static readonly Color border2    = Color.FromArgb( 70,  98,  81);  // #466251  --line-2

        // ── Dusk: title bar and top bar ──────────────────────────────────
        public static readonly Color dusk       = Color.FromArgb( 27,  21,  69);  // #1b1545  --dusk-deep
        public static readonly Color duskLine   = Color.FromArgb( 58,  48, 128);  // #3a3080  --dusk-line

        // ── Kernel: corn gold ────────────────────────────────────────────
        public static readonly Color accent     = Color.FromArgb(246, 196,  69);  // #f6c445  --kernel
        public static readonly Color accentHov  = Color.FromArgb(238, 240, 220);  // #eef0dc  --husk, same hover as the website buttons
        public static readonly Color accentDim  = Color.FromArgb(224, 169,  31);  // #e0a91f  --kernel-deep  pressed
        public static readonly Color accentGlow = Color.FromArgb( 54,  57,  31);  // #36391f  gold tint when selected
        public static readonly Color accentText = Color.FromArgb( 29,  23,   5);  // #1d1705  --kernel-ink  dark text on gold, orange and red

        // ── Sky: lavender secondary ──────────────────────────────────────
        public static readonly Color skyDeep    = Color.FromArgb( 94,  63, 214);  // #5e3fd6  --dusk-hi
        public static readonly Color skyPurple  = Color.FromArgb(185, 168, 255);  // #b9a8ff  --sky

        // ── Status ───────────────────────────────────────────────────────
        public static readonly Color success    = Color.FromArgb( 34, 197,  94);  // #22c55e  green
        public static readonly Color warning    = Color.FromArgb(240, 163,  94);  // #f0a35e  orange, kept apart from the gold accent
        public static readonly Color meteor     = Color.FromArgb(240, 163,  94);  // #f0a35e  attention orange (buttons, badges)
        public static readonly Color danger     = Color.FromArgb(248, 113, 113);  // #f87171  red
        public static readonly Color dangerGlow = Color.FromArgb( 58,  34,  30);  // #3a221e  dark red button fill
        public static readonly Color dangerLine = Color.FromArgb(122,  62,  58);  // #7a3e3a  dark red border / hover

        // ── Husk: text ───────────────────────────────────────────────────
        public static readonly Color textPri    = Color.FromArgb(238, 240, 220);  // #eef0dc  --husk
        public static readonly Color textDim    = Color.FromArgb(184, 195, 173);  // #b8c3ad  --husk-dim   body text on cards
        public static readonly Color textSec    = Color.FromArgb(142, 156, 135);  // #8e9c87  --husk-mute  labels, captions

        // Green, orange or red for a reading against its two thresholds.
        public static Color forLevel(float value, float warn, float crit) =>
            value > crit ? danger : value > warn ? warning : success;

        // ── Fonts ────────────────────────────────────────────────────────
        public const string monoFont  = "Courier New";
        public const string uiFont    = "Segoe UI";
        public const string emojiFont = "Segoe UI Emoji";

        // Every UI font goes through here. Sizes are given in points, but the Font is built in
        // PIXELS for the monitor the window is on (Dpi.Current). A plain point-size Font is
        // rasterised at the *system* DPI GDI captured at sign-in, so on a second monitor with
        // different scaling the text came out too big or too small next to controls that Dpi.S()
        // had already sized for that monitor.
        //
        // Cached and shared, one instance per (family, size, style): controls never dispose their
        // Font, so building one per label leaked a GDI+ font on every rebuild. Never dispose the
        // returned Font or wrap it in `using`.
        public static Font f(string family, float points, FontStyle style = FontStyle.Regular)
        {
            float px = (float)Math.Round(Dpi.S(points) * 96f / 72f, 2);
            var key  = (family, px, style);
            lock (_fonts)
            {
                if (!_fonts.TryGetValue(key, out var font))
                    _fonts[key] = font = new Font(family, px, style, GraphicsUnit.Pixel);
                return font;
            }
        }
        public static Font mono(float points, bool bold = false) => f(monoFont, points, bold ? FontStyle.Bold : FontStyle.Regular);
        public static Font ui(float points, bool bold = false)   => f(uiFont, points, bold ? FontStyle.Bold : FontStyle.Regular);

        private static readonly Dictionary<(string, float, FontStyle), Font> _fonts = new();
    }
}
