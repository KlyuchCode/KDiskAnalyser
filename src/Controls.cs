using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace KDiskAnalyser
{
    public class SpeedGaugeControl : FrameworkElement
    {
        private double _targetSpeedMB;
        private double _currentSpeedMB;
        private double _maxScaleMB = 200.0;
        private string _title = "СКОРОСТЬ I/O";

        public SpeedGaugeControl()
        {
            CompositionTarget.Rendering += OnRendering;
            Unloaded += delegate { CompositionTarget.Rendering -= OnRendering; };
        }

        public void SetSpeed(double bytesPerSec, string title)
        {
            _targetSpeedMB = Math.Max(0, bytesPerSec / (1024.0 * 1024.0));
            _title = title;

            double needed = _targetSpeedMB * 1.35;
            double[] steps = { 50, 100, 250, 500, 1000, 2000, 4000, 8000 };
            double chosen = steps[steps.Length - 1];
            for (int i = 0; i < steps.Length; i++)
            {
                if (needed <= steps[i])
                {
                    chosen = steps[i];
                    break;
                }
            }
            if (chosen > _maxScaleMB || _targetSpeedMB < _maxScaleMB * 0.15)
                _maxScaleMB = Math.Max(50, chosen);
        }

        private void OnRendering(object sender, EventArgs e)
        {
            double diff = _targetSpeedMB - _currentSpeedMB;
            if (Math.Abs(diff) > 0.01)
            {
                _currentSpeedMB += diff * 0.16;
                InvalidateVisual();
            }
            else if (_currentSpeedMB != _targetSpeedMB)
            {
                _currentSpeedMB = _targetSpeedMB;
                InvalidateVisual();
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 40 || h < 40) return;

            var p = ThemeManager.Current;
            double size = Math.Min(w, h);
            double radius = size * 0.40;
            Point center = new Point(w / 2.0, h / 2.0 + 6);

            double startAngle = 135.0;
            double totalSweep = 270.0;

            var trackPen = new Pen(new SolidColorBrush(p.Track), 10);
            trackPen.StartLineCap = PenLineCap.Round;
            trackPen.EndLineCap = PenLineCap.Round;
            DrawArc(dc, center, radius, startAngle, startAngle + totalSweep, trackPen);

            var tickPen = new Pen(new SolidColorBrush(Color.FromArgb(140, p.TextMuted.R, p.TextMuted.G, p.TextMuted.B)), 1.3);
            for (int i = 0; i <= 18; i++)
            {
                double angDeg = startAngle + (totalSweep * i / 18.0);
                double rad = angDeg * Math.PI / 180.0;
                double r1 = radius - 12;
                double r2 = (i % 3 == 0) ? radius - 20 : radius - 16;
                Point p1 = new Point(center.X + Math.Cos(rad) * r1, center.Y + Math.Sin(rad) * r1);
                Point p2 = new Point(center.X + Math.Cos(rad) * r2, center.Y + Math.Sin(rad) * r2);
                dc.DrawLine(tickPen, p1, p2);
            }

            double ratio = Math.Min(1.0, Math.Max(0.0, _currentSpeedMB / _maxScaleMB));
            double activeSweep = totalSweep * ratio;
            if (activeSweep > 1.0)
            {
                var activePen = new Pen(new SolidColorBrush(p.Accent), 10);
                activePen.StartLineCap = PenLineCap.Round;
                activePen.EndLineCap = PenLineCap.Round;
                DrawArc(dc, center, radius, startAngle, startAngle + activeSweep, activePen);
            }

            // Needle
            double needleDeg = startAngle + activeSweep;
            double needleRad = needleDeg * Math.PI / 180.0;
            Point needleTip = new Point(
                center.X + Math.Cos(needleRad) * (radius - 14),
                center.Y + Math.Sin(needleRad) * (radius - 14));
            Point needleTail = new Point(
                center.X - Math.Cos(needleRad) * 12,
                center.Y - Math.Sin(needleRad) * 12);

            var needlePen = new Pen(new SolidColorBrush(p.TextPrimary), 2.2);
            needlePen.StartLineCap = PenLineCap.Round;
            needlePen.EndLineCap = PenLineCap.Round;
            dc.DrawLine(needlePen, needleTail, needleTip);

            dc.DrawEllipse(new SolidColorBrush(p.BgCard),
                new Pen(new SolidColorBrush(p.Accent), 2.5),
                center, 7, 7);

            string valStr = _currentSpeedMB >= 100
                ? string.Format("{0:F0}", _currentSpeedMB)
                : string.Format("{0:F1}", _currentSpeedMB);

            var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var valText = new FormattedText(
                valStr,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                24,
                new SolidColorBrush(p.TextPrimary),
                dpi);
            dc.DrawText(valText, new Point(center.X - valText.Width / 2.0, center.Y + 16));

            var unitText = new FormattedText(
                string.Format(LangManager.T("ScaleLabel"), _maxScaleMB.ToString("F0")),
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface("Segoe UI"),
                10,
                new SolidColorBrush(p.TextMuted),
                dpi);
            dc.DrawText(unitText, new Point(center.X - unitText.Width / 2.0, center.Y + 44));

            var titleText = new FormattedText(
                _title,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal),
                10.5,
                new SolidColorBrush(p.TextMuted),
                dpi);
            dc.DrawText(titleText, new Point(center.X - titleText.Width / 2.0, center.Y - radius - 20));
        }

        private static void DrawArc(DrawingContext dc, Point center, double radius, double startDeg, double endDeg, Pen pen)
        {
            double startRad = startDeg * Math.PI / 180.0;
            double endRad = endDeg * Math.PI / 180.0;
            Point p0 = new Point(center.X + Math.Cos(startRad) * radius, center.Y + Math.Sin(startRad) * radius);
            Point p1 = new Point(center.X + Math.Cos(endRad) * radius, center.Y + Math.Sin(endRad) * radius);
            bool isLarge = (endDeg - startDeg) > 180.0;
            var geom = new StreamGeometry();
            using (var ctx = geom.Open())
            {
                ctx.BeginFigure(p0, false, false);
                ctx.ArcTo(p1, new Size(radius, radius), 0, isLarge, SweepDirection.Clockwise, true, false);
            }
            geom.Freeze();
            dc.DrawGeometry(null, pen, geom);
        }
    }

    public class HealthRingControl : FrameworkElement
    {
        private double? _targetPercent;
        private double _currentPercent = 0;
        private string _label = "СОСТОЯНИЕ";
        private Color? _customColor;

        public HealthRingControl()
        {
            CompositionTarget.Rendering += OnRendering;
            Unloaded += delegate { CompositionTarget.Rendering -= OnRendering; };
        }

        public void SetValue(double? percent, string label, Color? customColor)
        {
            _targetPercent = percent.HasValue ? (double?)Math.Max(0, Math.Min(100, percent.Value)) : null;
            _label = label;
            _customColor = customColor;
            InvalidateVisual();
        }

        private void OnRendering(object sender, EventArgs e)
        {
            double target = _targetPercent.HasValue ? _targetPercent.Value : 0;
            double diff = target - _currentPercent;
            if (Math.Abs(diff) > 0.1)
            {
                _currentPercent += diff * 0.14;
                InvalidateVisual();
            }
            else if (_currentPercent != target)
            {
                _currentPercent = target;
                InvalidateVisual();
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 40 || h < 40) return;

            var p = ThemeManager.Current;
            double radius = Math.Min(w, h) * 0.38;
            Point center = new Point(w / 2.0, h / 2.0);

            var bgPen = new Pen(new SolidColorBrush(p.Track), 10);
            dc.DrawEllipse(null, bgPen, center, radius, radius);

            Color ringCol = p.TextMuted;
            if (_targetPercent.HasValue)
            {
                if (_customColor.HasValue) ringCol = _customColor.Value;
                else if (_targetPercent.Value >= 85) ringCol = p.Green;
                else if (_targetPercent.Value >= 60) ringCol = p.Amber;
                else ringCol = p.Red;

                double sweep = 359.9 * (_currentPercent / 100.0);
                if (sweep > 1.0)
                {
                    var fgPen = new Pen(new SolidColorBrush(ringCol), 10);
                    fgPen.StartLineCap = PenLineCap.Round;
                    fgPen.EndLineCap = PenLineCap.Round;
                    DrawArc(dc, center, radius, -90, -90 + sweep, fgPen);
                }
            }

            var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            string mainStr = _targetPercent.HasValue ? string.Format("{0:F0}%", _currentPercent) : "Н/Д";
            var pctText = new FormattedText(
                mainStr,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                22,
                new SolidColorBrush(p.TextPrimary),
                dpi);
            dc.DrawText(pctText, new Point(center.X - pctText.Width / 2.0, center.Y - 17));

            var lblText = new FormattedText(
                _label,
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface("Segoe UI"),
                10,
                new SolidColorBrush(p.TextMuted),
                dpi);
            dc.DrawText(lblText, new Point(center.X - lblText.Width / 2.0, center.Y + 11));
        }

        private static void DrawArc(DrawingContext dc, Point center, double radius, double startDeg, double endDeg, Pen pen)
        {
            double startRad = startDeg * Math.PI / 180.0;
            double endRad = endDeg * Math.PI / 180.0;
            Point p0 = new Point(center.X + Math.Cos(startRad) * radius, center.Y + Math.Sin(startRad) * radius);
            Point p1 = new Point(center.X + Math.Cos(endRad) * radius, center.Y + Math.Sin(endRad) * radius);
            bool isLarge = (endDeg - startDeg) > 180.0;

            var geom = new StreamGeometry();
            using (var ctx = geom.Open())
            {
                ctx.BeginFigure(p0, false, false);
                ctx.ArcTo(p1, new Size(radius, radius), 0, isLarge, SweepDirection.Clockwise, true, false);
            }
            geom.Freeze();
            dc.DrawGeometry(null, pen, geom);
        }
    }

    public class LiveSpeedChart : FrameworkElement
    {
        private double[] _read = new double[60];
        private double[] _write = new double[60];

        public void UpdateData(IEnumerable<double> readBytes, IEnumerable<double> writeBytes)
        {
            _read = readBytes != null ? readBytes.ToArray() : new double[60];
            _write = writeBytes != null ? writeBytes.ToArray() : new double[60];
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth;
            double h = ActualHeight;
            if (w < 60 || h < 40) return;

            var p = ThemeManager.Current;
            double padL = 8, padR = 8, padT = 18, padB = 10;
            double cw = w - padL - padR;
            double ch = h - padT - padB;

            var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(70, p.Border.R, p.Border.G, p.Border.B)), 1);
            gridPen.DashStyle = DashStyles.Dash;
            for (int i = 0; i <= 3; i++)
            {
                double y = padT + ch * i / 3.0;
                dc.DrawLine(gridPen, new Point(padL, y), new Point(w - padR, y));
            }

            double maxVal = 1024.0 * 1024.0;
            for (int i = 0; i < _read.Length; i++) if (_read[i] > maxVal) maxVal = _read[i];
            for (int i = 0; i < _write.Length; i++) if (_write[i] > maxVal) maxVal = _write[i];
            maxVal *= 1.15;

            DrawSeries(dc, _read, maxVal, padL, padT, cw, ch, p.Accent);
            DrawSeries(dc, _write, maxVal, padL, padT, cw, ch, p.WriteAccent);

            var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var maxLabel = new FormattedText(
                LangManager.T("ChartScale") + FormatHelper.FormatSpeed(maxVal),
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                new Typeface("Segoe UI"),
                10,
                new SolidColorBrush(p.TextMuted),
                dpi);
            dc.DrawText(maxLabel, new Point(padL + 2, 1));
        }

        private static void DrawSeries(DrawingContext dc, double[] data, double maxVal, double x0, double y0, double cw, double ch, Color col)
        {
            if (data == null || data.Length < 2) return;

            var lineGeom = new StreamGeometry();
            var areaGeom = new StreamGeometry();
            int n = data.Length;

            using (var lctx = lineGeom.Open())
            using (var actx = areaGeom.Open())
            {
                for (int i = 0; i < n; i++)
                {
                    double x = x0 + cw * i / (n - 1);
                    double norm = Math.Min(1.0, Math.Max(0.0, data[i] / maxVal));
                    double y = y0 + ch * (1.0 - norm);

                    if (i == 0)
                    {
                        lctx.BeginFigure(new Point(x, y), false, false);
                        actx.BeginFigure(new Point(x, y0 + ch), true, true);
                        actx.LineTo(new Point(x, y), true, false);
                    }
                    else
                    {
                        lctx.LineTo(new Point(x, y), true, false);
                        actx.LineTo(new Point(x, y), true, false);
                    }

                    if (i == n - 1)
                        actx.LineTo(new Point(x, y0 + ch), true, false);
                }
            }

            lineGeom.Freeze();
            areaGeom.Freeze();

            var fillBrush = new LinearGradientBrush(
                Color.FromArgb(50, col.R, col.G, col.B),
                Color.FromArgb(4, col.R, col.G, col.B),
                90.0);
            dc.DrawGeometry(fillBrush, null, areaGeom);

            var pen = new Pen(new SolidColorBrush(col), 2.0);
            dc.DrawGeometry(null, pen, lineGeom);
        }
    }
}
