using System;
using System.Windows.Media;

namespace KDiskAnalyser
{
    public class AppPalette
    {
        public bool IsDark { get; set; }
        public Color BgMain { get; set; }
        public Color BgHeader { get; set; }
        public Color BgCard { get; set; }
        public Color BgSubCard { get; set; }
        public Color BgHover { get; set; }
        public Color Border { get; set; }
        public Color Track { get; set; }
        public Color TextPrimary { get; set; }
        public Color TextMuted { get; set; }
        public Color Accent { get; set; }
        public Color WriteAccent { get; set; }
        public Color Green { get; set; }
        public Color Amber { get; set; }
        public Color Red { get; set; }
    }

    public static class ThemeManager
    {
        public static readonly AppPalette Dark = new AppPalette
        {
            IsDark = true,
            BgMain = Color.FromRgb(17, 19, 23),
            BgHeader = Color.FromRgb(22, 25, 31),
            BgCard = Color.FromRgb(25, 28, 34),
            BgSubCard = Color.FromRgb(31, 35, 43),
            BgHover = Color.FromRgb(36, 41, 51),
            Border = Color.FromRgb(46, 52, 64),
            Track = Color.FromRgb(40, 45, 55),
            TextPrimary = Color.FromRgb(230, 237, 243),
            TextMuted = Color.FromRgb(139, 148, 158),
            Accent = Color.FromRgb(47, 129, 247),
            WriteAccent = Color.FromRgb(210, 153, 34),
            Green = Color.FromRgb(46, 160, 67),
            Amber = Color.FromRgb(210, 153, 34),
            Red = Color.FromRgb(248, 81, 73)
        };

        public static readonly AppPalette Light = new AppPalette
        {
            IsDark = false,
            BgMain = Color.FromRgb(243, 245, 248),
            BgHeader = Color.FromRgb(255, 255, 255),
            BgCard = Color.FromRgb(255, 255, 255),
            BgSubCard = Color.FromRgb(246, 248, 250),
            BgHover = Color.FromRgb(234, 239, 245),
            Border = Color.FromRgb(208, 215, 222),
            Track = Color.FromRgb(226, 232, 240),
            TextPrimary = Color.FromRgb(31, 35, 40),
            TextMuted = Color.FromRgb(101, 109, 118),
            Accent = Color.FromRgb(9, 105, 218),
            WriteAccent = Color.FromRgb(154, 103, 0),
            Green = Color.FromRgb(26, 127, 55),
            Amber = Color.FromRgb(154, 103, 0),
            Red = Color.FromRgb(207, 34, 46)
        };

        public static AppPalette Current = Dark;
    }
}
