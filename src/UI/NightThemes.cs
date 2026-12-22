using System;
using System.Windows;
using System.Windows.Media;

namespace SleepTimerApp.UI
{
    public sealed class NightThemePalette
    {
        public string Name;
        public string Subtitle;
        public string SwatchHex;

        // Background 3-stop gradient
        public string BgTopHex;
        public string BgMidHex;
        public string BgBottomHex;

        // Ambient night-sky glow orbs
        public string GlowPrimaryHex;
        public string GlowSecondaryHex;
        public string GlowTertiaryHex;

        // Distant night mountain silhouettes
        public string MountainBackHex;
        public string MountainFrontHex;

        // Moon & stars tint
        public string MoonFillHex;
        public string MoonGlowHex;
        public string StarTintHex;

        // Outer frame & glass cards
        public string WindowBorderHex;
        public string CardBgHex;
        public string CardBorderHex;
        public string InputBgHex;
        public string InputBorderHex;

        // Primary action button gradient
        public string PrimaryStartHex;
        public string PrimaryEndHex;
        public string PrimaryHoverStartHex;
        public string PrimaryHoverEndHex;

        // Functional multi-color accents
        public string AccentPillBgHex;
        public string AccentPillBorderHex;
        public string AccentTextHex;
        public string WarmAmberHex;
        public string WarmAmberSoftHex;
        public string MintSuccessHex;
        public string MintSoftBgHex;
        public string GuardBadgeHex;
        public string GuardSoftBgHex;

        // Danger / Stop button gradient
        public string DangerStartHex;
        public string DangerEndHex;

        // Typography
        public string TextPrimaryHex;
        public string TextSecondaryHex;
        public string TextMutedHex;

        public static Color ParseColor(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        public static SolidColorBrush Brush(string hex)
        {
            SolidColorBrush b = new SolidColorBrush(ParseColor(hex));
            b.Freeze();
            return b;
        }

        public static LinearGradientBrush Linear(string hex1, string hex2, Point start, Point end)
        {
            LinearGradientBrush g = new LinearGradientBrush(ParseColor(hex1), ParseColor(hex2), start, end);
            g.Freeze();
            return g;
        }

        public static LinearGradientBrush Linear3(string hex1, string hex2, string hex3)
        {
            LinearGradientBrush g = new LinearGradientBrush();
            g.StartPoint = new Point(0.05, 0.0);
            g.EndPoint = new Point(0.95, 1.0);
            g.GradientStops.Add(new GradientStop(ParseColor(hex1), 0.0));
            g.GradientStops.Add(new GradientStop(ParseColor(hex2), 0.52));
            g.GradientStops.Add(new GradientStop(ParseColor(hex3), 1.0));
            g.Freeze();
            return g;
        }

        public static RadialGradientBrush GlowOrb(string hex, byte centerAlpha)
        {
            Color c = ParseColor(hex);
            Color center = Color.FromArgb(centerAlpha, c.R, c.G, c.B);
            Color mid = Color.FromArgb((byte)(centerAlpha / 3), c.R, c.G, c.B);
            Color edge = Color.FromArgb(0, c.R, c.G, c.B);
            RadialGradientBrush r = new RadialGradientBrush();
            r.GradientStops.Add(new GradientStop(center, 0.0));
            r.GradientStops.Add(new GradientStop(mid, 0.55));
            r.GradientStops.Add(new GradientStop(edge, 1.0));
            r.Freeze();
            return r;
        }
    }

    public static class NightThemes
    {
        public static readonly NightThemePalette[] All = new NightThemePalette[]
        {
            // 0: 星夜靛蓝 (Midnight Indigo)
            new NightThemePalette
            {
                Name = "星夜靛蓝",
                Subtitle = "Midnight Indigo",
                SwatchHex = "#637EFF",
                BgTopHex = "#0B1124",
                BgMidHex = "#121B36",
                BgBottomHex = "#1B1736",
                GlowPrimaryHex = "#5A8BFF",
                GlowSecondaryHex = "#9D6BFF",
                GlowTertiaryHex = "#34D8C6",
                MountainBackHex = "#1A2548",
                MountainFrontHex = "#101730",
                MoonFillHex = "#FDE3A2",
                MoonGlowHex = "#FFDA85",
                StarTintHex = "#DDE8FF",
                WindowBorderHex = "#384B82",
                CardBgHex = "#2419284C",
                CardBorderHex = "#2E8FA8FF",
                InputBgHex = "#48090F22",
                InputBorderHex = "#4A7D9AFF",
                PrimaryStartHex = "#557BFF",
                PrimaryEndHex = "#865DFF",
                PrimaryHoverStartHex = "#698BFF",
                PrimaryHoverEndHex = "#9973FF",
                AccentPillBgHex = "#305B7CFF",
                AccentPillBorderHex = "#807FA1FF",
                AccentTextHex = "#B7CAFF",
                WarmAmberHex = "#F6BF65",
                WarmAmberSoftHex = "#28F6BF65",
                MintSuccessHex = "#48DFB9",
                MintSoftBgHex = "#2248DFB9",
                GuardBadgeHex = "#78A8FF",
                GuardSoftBgHex = "#246696FF",
                DangerStartHex = "#E45266",
                DangerEndHex = "#B9364E",
                TextPrimaryHex = "#F3F6FF",
                TextSecondaryHex = "#A7B5D8",
                TextMutedHex = "#7483A8"
            },

            // 1: 极光青黛 (Aurora Teal)
            new NightThemePalette
            {
                Name = "极光青黛",
                Subtitle = "Aurora Teal",
                SwatchHex = "#2ED9C3",
                BgTopHex = "#07161E",
                BgMidHex = "#0D2430",
                BgBottomHex = "#13233A",
                GlowPrimaryHex = "#2CE5C6",
                GlowSecondaryHex = "#3B9CFF",
                GlowTertiaryHex = "#8075FF",
                MountainBackHex = "#123241",
                MountainFrontHex = "#0A1E29",
                MoonFillHex = "#D8FFF5",
                MoonGlowHex = "#59F0D8",
                StarTintHex = "#D2FFF8",
                WindowBorderHex = "#2B5B6E",
                CardBgHex = "#28112F3D",
                CardBorderHex = "#3056E0CE",
                InputBgHex = "#4A07161F",
                InputBorderHex = "#4E4AD8C8",
                PrimaryStartHex = "#1CC7B1",
                PrimaryEndHex = "#2F89FF",
                PrimaryHoverStartHex = "#2ED8C2",
                PrimaryHoverEndHex = "#489BFF",
                AccentPillBgHex = "#2C22C9B6",
                AccentPillBorderHex = "#8045E4CF",
                AccentTextHex = "#9DF7E9",
                WarmAmberHex = "#F5CA73",
                WarmAmberSoftHex = "#28F5CA73",
                MintSuccessHex = "#4CE5AA",
                MintSoftBgHex = "#224CE5AA",
                GuardBadgeHex = "#5CC8FF",
                GuardSoftBgHex = "#245CC8FF",
                DangerStartHex = "#E2576B",
                DangerEndHex = "#BC3B52",
                TextPrimaryHex = "#EFFCFC",
                TextSecondaryHex = "#9AC2CE",
                TextMutedHex = "#6B919E"
            },

            // 2: 暮紫星云 (Twilight Nebula)
            new NightThemePalette
            {
                Name = "暮紫星云",
                Subtitle = "Twilight Nebula",
                SwatchHex = "#C26BFF",
                BgTopHex = "#160E26",
                BgMidHex = "#221438",
                BgBottomHex = "#2D183C",
                GlowPrimaryHex = "#C66BFF",
                GlowSecondaryHex = "#FF74A4",
                GlowTertiaryHex = "#6A8CFF",
                MountainBackHex = "#321D4D",
                MountainFrontHex = "#1D1030",
                MoonFillHex = "#FFE1C8",
                MoonGlowHex = "#FF99C8",
                StarTintHex = "#F6E2FF",
                WindowBorderHex = "#5B3B7C",
                CardBgHex = "#2A2B1845",
                CardBorderHex = "#36D18CFF",
                InputBgHex = "#48140B24",
                InputBorderHex = "#52C57CFF",
                PrimaryStartHex = "#9E5BFF",
                PrimaryEndHex = "#E45F99",
                PrimaryHoverStartHex = "#B072FF",
                PrimaryHoverEndHex = "#F074AA",
                AccentPillBgHex = "#30AE64FF",
                AccentPillBorderHex = "#80D18FFF",
                AccentTextHex = "#E3C2FF",
                WarmAmberHex = "#F8B878",
                WarmAmberSoftHex = "#2AF8B878",
                MintSuccessHex = "#5CE0C8",
                MintSoftBgHex = "#225CE0C8",
                GuardBadgeHex = "#F392C6",
                GuardSoftBgHex = "#24F392C6",
                DangerStartHex = "#EB546E",
                DangerEndHex = "#BE3554",
                TextPrimaryHex = "#FAF3FF",
                TextSecondaryHex = "#C5B0DA",
                TextMutedHex = "#8C75A6"
            },

            // 3: 暖夜琥珀 (Amber Nocturne)
            new NightThemePalette
            {
                Name = "暖夜琥珀",
                Subtitle = "Amber Nocturne",
                SwatchHex = "#F0A44B",
                BgTopHex = "#161210",
                BgMidHex = "#221A17",
                BgBottomHex = "#291E1C",
                GlowPrimaryHex = "#F5A547",
                GlowSecondaryHex = "#D96658",
                GlowTertiaryHex = "#7B6DD6",
                MountainBackHex = "#342620",
                MountainFrontHex = "#1E1613",
                MoonFillHex = "#FFE3A4",
                MoonGlowHex = "#F5B35C",
                StarTintHex = "#FFF0D6",
                WindowBorderHex = "#5E4638",
                CardBgHex = "#2C2E211A",
                CardBorderHex = "#34F0B26C",
                InputBgHex = "#4A140F0C",
                InputBorderHex = "#54E5A55E",
                PrimaryStartHex = "#E58E35",
                PrimaryEndHex = "#D45F48",
                PrimaryHoverStartHex = "#F09F4B",
                PrimaryHoverEndHex = "#E2715A",
                AccentPillBgHex = "#30E5943B",
                AccentPillBorderHex = "#80F3B469",
                AccentTextHex = "#FFD59E",
                WarmAmberHex = "#F9C66B",
                WarmAmberSoftHex = "#2AF9C66B",
                MintSuccessHex = "#5ED4AD",
                MintSoftBgHex = "#225ED4AD",
                GuardBadgeHex = "#F3A96A",
                GuardSoftBgHex = "#24F3A96A",
                DangerStartHex = "#DE4F5A",
                DangerEndHex = "#B33342",
                TextPrimaryHex = "#FFF7EE",
                TextSecondaryHex = "#CEBAAC",
                TextMutedHex = "#957E70"
            }
        };

        public static NightThemePalette Get(int index)
        {
            if (index < 0 || index >= All.Length) return All[0];
            return All[index];
        }
    }
}
