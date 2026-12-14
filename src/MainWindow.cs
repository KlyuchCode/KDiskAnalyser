using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Principal;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace KDiskAnalyser
{
    public class MainWindow : Window
    {
        private readonly TelemetryService _telemetry = new TelemetryService();
        private readonly DiskAnalyzer _analyzer = new DiskAnalyzer();
        private readonly DispatcherTimer _liveTimer;
        private readonly DispatcherTimer _ramTimer;
        private readonly DispatcherTimer _dailyUpdateTimer;

        private Border _updateBanner;
        private TextBlock _updateBannerText;
        private string _pendingUpdateUrl;

        private List<DiskInfo> _disks = new List<DiskInfo>();
        private DiskInfo _selectedDisk;
        private int _activeTab = 0; // 0=Disks, 1=RAM, 2=Analyzer, 3=Versions

        // Navigation buttons
        private Button _tabBtnDisks;
        private Button _tabBtnRam;
        private Button _tabBtnAnalyzer;
        private Button _tabBtnVersions;
        private Button _tabBtnSettings;
        private Button _themeToggleBtn;

        // Views
        private Grid _viewDisks;
        private Grid _viewRam;
        private Grid _viewAnalyzer;
        private Grid _viewVersions;
        private Grid _viewSettings;

        // Disks view elements
        private StackPanel _diskListPanel;
        private TextBlock _totalStorageText;
        private readonly Dictionary<string, Border> _diskCardBorders = new Dictionary<string, Border>();
        private readonly Dictionary<string, TextBlock> _diskCardSpeeds = new Dictionary<string, TextBlock>();
        private readonly Dictionary<string, Ellipse> _diskCardDots = new Dictionary<string, Ellipse>();

        private TextBlock _heroTitle;
        private TextBlock _heroSubtitle;
        private TextBlock _heroSpace;
        private TextBlock _heroSmartDetails;
        private Border _heroCapFill;
        private SpeedGaugeControl _speedGauge;
        private HealthRingControl _healthRing;
        private TextBlock _healthDescText;
        private TextBlock _healthSourceText;
        private TextBlock _statReadText;
        private TextBlock _statWriteText;
        private TextBlock _statActiveText;
        private TextBlock _statQueueText;
        private LiveSpeedChart _speedChart;
        private StackPanel _procIoList;
        private StackPanel _fileActivityList;
        private TextBlock _fileWatchTitle;

        // RAM view elements
        private HealthRingControl _ramRing;
        private TextBlock _ramUsedText;
        private TextBlock _ramAvailText;
        private TextBlock _ramTotalText;
        private StackPanel _ramProcessList;

        // Analyzer view elements
        private ComboBox _analyzerDriveCombo;
        private Button _btnStartAnalyze;
        private Button _btnStopAnalyze;
        private ProgressBar _analyzeProgress;
        private TextBlock _analyzeStatusText;
        private StackPanel _heavyAppsPanel;
        private StackPanel _heavyFoldersPanel;
        private CancellationTokenSource _analyzeCts;

        // Footer
        private TextBlock _footerSummary;
        private TextBlock _updateStatusText;

        public MainWindow()
        {
            SettingsManager.Load();
            Title = "KDiskAnalyser v" + AppVersion.Current + " — KlyuchCode";
            Width = 1240;
            Height = 820;
            MinWidth = 1020;
            MinHeight = 680;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            Background = new SolidColorBrush(ThemeManager.Current.BgMain);

            BuildUI();

            _liveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            _liveTimer.Tick += OnLiveTick;

            _ramTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(2000) };
            _ramTimer.Tick += OnRamTick;

            _dailyUpdateTimer = new DispatcherTimer { Interval = TimeSpan.FromHours(24) };
            _dailyUpdateTimer.Tick += delegate { CheckUpdateSilently(); };
            _dailyUpdateTimer.Start();

            Loaded += OnWindowLoaded;

            Closed += delegate
            {
                _liveTimer.Stop();
                _ramTimer.Stop();
                _dailyUpdateTimer.Stop();
                if (_analyzeCts != null) _analyzeCts.Cancel();
                _telemetry.Dispose();
            };
        }

        private void BuildUI()
        {
            var p = ThemeManager.Current;
            Background = new SolidColorBrush(p.BgMain);

            var outerBorder = new Border
            {
                Background = new SolidColorBrush(p.BgMain),
                BorderBrush = new SolidColorBrush(p.Border),
                BorderThickness = new Thickness(1)
            };

            var rootGrid = new Grid();
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(52) });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            rootGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(32) });

            var header = BuildHeader();
            Grid.SetRow(header, 0);
            rootGrid.Children.Add(header);

            _updateBanner = BuildUpdateBanner();
            Grid.SetRow(_updateBanner, 1);
            rootGrid.Children.Add(_updateBanner);

            var bodyContainer = new Grid { Margin = new Thickness(14, 10, 14, 10) };
            _viewDisks = BuildDisksView();
            _viewRam = BuildRamView();
            _viewAnalyzer = BuildAnalyzerView();
            _viewVersions = BuildVersionsView();
            _viewSettings = BuildSettingsView();

            _viewRam.Visibility = Visibility.Collapsed;
            _viewAnalyzer.Visibility = Visibility.Collapsed;
            _viewVersions.Visibility = Visibility.Collapsed;
            _viewSettings.Visibility = Visibility.Collapsed;

            bodyContainer.Children.Add(_viewDisks);
            bodyContainer.Children.Add(_viewRam);
            bodyContainer.Children.Add(_viewAnalyzer);
            bodyContainer.Children.Add(_viewVersions);
            bodyContainer.Children.Add(_viewSettings);
            Grid.SetRow(bodyContainer, 2);
            rootGrid.Children.Add(bodyContainer);

            var footer = BuildFooter();
            Grid.SetRow(footer, 3);
            rootGrid.Children.Add(footer);

            outerBorder.Child = rootGrid;
            Content = outerBorder;
        }

        private Border BuildHeader()
        {
            var p = ThemeManager.Current;
            var bar = new Border
            {
                Background = new SolidColorBrush(p.BgHeader),
                BorderBrush = new SolidColorBrush(p.Border),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(16, 0, 10, 0)
            };
            bar.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e)
            {
                if (e.ClickCount == 2) ToggleMaximize();
                else DragMove();
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Brand
            var brandPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            var logoBox = new Border
            {
                Width = 22,
                Height = 22,
                Background = new SolidColorBrush(Color.FromRgb(25, 28, 34)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(56, 62, 74)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Margin = new Thickness(0, 0, 10, 0)
            };
            var logoGrid = new Grid();
            logoGrid.Children.Add(new System.Windows.Shapes.Path
            {
                Stroke = new SolidColorBrush(p.Accent),
                StrokeThickness = 2.2,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Data = Geometry.Parse("M 5,15 A 6.5,6.5 0 1 1 15.5,14"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
            logoGrid.Children.Add(new Ellipse
            {
                Width = 4.5,
                Height = 4.5,
                Fill = new SolidColorBrush(p.Accent),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
            logoBox.Child = logoGrid;
            brandPanel.Children.Add(logoBox);
            brandPanel.Children.Add(new TextBlock
            {
                Text = "KDiskAnalyser",
                FontSize = 15.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(p.TextPrimary),
                VerticalAlignment = VerticalAlignment.Center
            });
            brandPanel.Children.Add(new Border
            {
                Background = new SolidColorBrush(p.BgSubCard),
                BorderBrush = new SolidColorBrush(p.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(6, 2, 6, 2),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = "v" + AppVersion.Current,
                    FontSize = 10.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(p.Accent)
                }
            });
            brandPanel.Children.Add(new TextBlock
            {
                Text = AppVersion.Author,
                FontSize = 11.5,
                Foreground = new SolidColorBrush(p.TextMuted),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
            Grid.SetColumn(brandPanel, 0);
            grid.Children.Add(brandPanel);

            // Tabs
            var navPanel = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            _tabBtnDisks = CreateNavButton(LangManager.T("TabDisks"), _activeTab == 0, delegate { SwitchTab(0); });
            _tabBtnRam = CreateNavButton(LangManager.T("TabRam"), _activeTab == 1, delegate { SwitchTab(1); });
            _tabBtnAnalyzer = CreateNavButton(LangManager.T("TabAnalyzer"), _activeTab == 2, delegate { SwitchTab(2); });
            _tabBtnSettings = CreateNavButton(LangManager.T("TabSettings"), _activeTab == 3, delegate { SwitchTab(3); });
            _tabBtnVersions = CreateNavButton(LangManager.T("TabVersions"), _activeTab == 4, delegate { SwitchTab(4); });

            navPanel.Children.Add(_tabBtnDisks);
            navPanel.Children.Add(_tabBtnRam);
            navPanel.Children.Add(_tabBtnAnalyzer);
            navPanel.Children.Add(_tabBtnSettings);
            navPanel.Children.Add(_tabBtnVersions);
            Grid.SetColumn(navPanel, 1);
            grid.Children.Add(navPanel);

            // Right controls
            var rightPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            _themeToggleBtn = CreateStyledButton(
                p.IsDark ? LangManager.T("ThemeDark") : LangManager.T("ThemeLight"),
                p.BgSubCard, p.TextPrimary, p.Border,
                new Thickness(10, 4, 10, 4), 11.5);
            _themeToggleBtn.Margin = new Thickness(0, 0, 10, 0);
            _themeToggleBtn.Click += delegate { ToggleTheme(); };
            rightPanel.Children.Add(_themeToggleBtn);

            rightPanel.Children.Add(CreateWinBtn("min", false, delegate { WindowState = WindowState.Minimized; }));
            rightPanel.Children.Add(CreateWinBtn("max", false, delegate { ToggleMaximize(); }));
            rightPanel.Children.Add(CreateWinBtn("close", true, delegate { Close(); }));

            Grid.SetColumn(rightPanel, 2);
            grid.Children.Add(rightPanel);

            bar.Child = grid;
            return bar;
        }

        private Grid BuildDisksView()
        {
            var p = ThemeManager.Current;
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(270) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Sidebar
            var leftCard = CreateCard();
            leftCard.Padding = new Thickness(10);
            var leftStack = new DockPanel();
            var sideHeader = new Grid { Margin = new Thickness(4, 2, 4, 8) };
            sideHeader.Children.Add(new TextBlock
            {
                Text = LangManager.T("DrivesHeader"),
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(p.TextMuted),
                VerticalAlignment = VerticalAlignment.Center
            });
            _totalStorageText = new TextBlock
            {
                Text = "",
                FontSize = 10,
                Foreground = new SolidColorBrush(p.TextMuted),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            sideHeader.Children.Add(_totalStorageText);
            DockPanel.SetDock(sideHeader, Dock.Top);
            leftStack.Children.Add(sideHeader);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _diskListPanel = new StackPanel();
            scroll.Content = _diskListPanel;
            leftStack.Children.Add(scroll);
            leftCard.Child = leftStack;
            Grid.SetColumn(leftCard, 0);
            grid.Children.Add(leftCard);

            // Right dashboard
            var rightGrid = new Grid();
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // Hero
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(210) }); // Gauges + Stats
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(155) }); // Chart
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(10) });
            rightGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) }); // Live Processes + File Activity

            // Hero Card
            var heroCard = CreateCard();
            heroCard.Padding = new Thickness(16, 12, 16, 12);
            var heroGrid = new Grid();
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            heroGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var heroLeft = new StackPanel();
            _heroTitle = new TextBlock
            {
                Text = "Загрузка...",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(p.TextPrimary)
            };
            _heroSubtitle = new TextBlock
            {
                Text = "Модель • Интерфейс",
                FontSize = 12,
                Foreground = new SolidColorBrush(p.Accent),
                Margin = new Thickness(0, 2, 0, 0)
            };
            heroLeft.Children.Add(_heroTitle);
            heroLeft.Children.Add(_heroSubtitle);
            Grid.SetColumn(heroLeft, 0);
            heroGrid.Children.Add(heroLeft);

            var heroRight = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            _heroSpace = new TextBlock
            {
                Text = "Свободно: --",
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(p.TextPrimary),
                HorizontalAlignment = HorizontalAlignment.Right
            };
            _heroSmartDetails = new TextBlock
            {
                Text = "SMART: --",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(p.TextMuted),
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 2, 0, 0)
            };
            heroRight.Children.Add(_heroSpace);
            heroRight.Children.Add(_heroSmartDetails);
            Grid.SetColumn(heroRight, 1);
            heroGrid.Children.Add(heroRight);

            var heroWrap = new StackPanel();
            heroWrap.Children.Add(heroGrid);
            var heroCapTrack = new Border
            {
                Height = 4,
                Background = new SolidColorBrush(p.Track),
                CornerRadius = new CornerRadius(2),
                Margin = new Thickness(0, 10, 0, 0)
            };
            _heroCapFill = new Border
            {
                Height = 4,
                HorizontalAlignment = HorizontalAlignment.Left,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(p.Accent),
                Width = 0
            };
            heroCapTrack.Child = _heroCapFill;
            heroWrap.Children.Add(heroCapTrack);
            heroCard.Child = heroWrap;
            Grid.SetRow(heroCard, 0);
            rightGrid.Children.Add(heroCard);

            // Middle 3 cards
            var midGrid = new Grid();
            midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            midGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var gaugeCard = CreateCard();
            _speedGauge = new SpeedGaugeControl();
            gaugeCard.Child = _speedGauge;
            Grid.SetColumn(gaugeCard, 0);
            midGrid.Children.Add(gaugeCard);

            var healthCard = CreateCard();
            var healthGrid = new Grid();
            healthGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            healthGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _healthRing = new HealthRingControl { Margin = new Thickness(6, 6, 6, 0) };
            var hBottom = new StackPanel { Margin = new Thickness(8, 0, 8, 8) };
            _healthDescText = new TextBlock
            {
                Text = "Состояние: --",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(p.TextPrimary),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            _healthSourceText = new TextBlock
            {
                Text = "Источник: --",
                FontSize = 10,
                Foreground = new SolidColorBrush(p.TextMuted),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            hBottom.Children.Add(_healthDescText);
            hBottom.Children.Add(_healthSourceText);
            Grid.SetRow(_healthRing, 0);
            Grid.SetRow(hBottom, 1);
            healthGrid.Children.Add(_healthRing);
            healthGrid.Children.Add(hBottom);
            healthCard.Child = healthGrid;
            Grid.SetColumn(healthCard, 2);
            midGrid.Children.Add(healthCard);

            var statsCard = CreateCard();
            statsCard.Padding = new Thickness(14, 12, 14, 12);
            var statsStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            statsStack.Children.Add(new TextBlock
            {
                Text = LangManager.T("DiskMetricsHeader"),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(p.TextMuted),
                Margin = new Thickness(0, 0, 0, 10)
            });
            _statReadText = AddStatRow(statsStack, LangManager.T("Read"), "0.0", p.Accent);
            _statWriteText = AddStatRow(statsStack, LangManager.T("Write"), "0.0", p.WriteAccent);
            _statActiveText = AddStatRow(statsStack, LangManager.T("Activity"), "0%", p.Green);
            _statQueueText = AddStatRow(statsStack, LangManager.T("QueueIo"), "0.00", p.TextPrimary);
            statsCard.Child = statsStack;
            Grid.SetColumn(statsCard, 4);
            midGrid.Children.Add(statsCard);

            Grid.SetRow(midGrid, 2);
            rightGrid.Children.Add(midGrid);

            // Live Speed Chart
            var chartCard = CreateCard();
            chartCard.Padding = new Thickness(12, 8, 12, 8);
            var chartDock = new DockPanel();
            var chartHeader = new Grid { Margin = new Thickness(0, 0, 0, 4) };
            chartHeader.Children.Add(new TextBlock
            {
                Text = LangManager.T("ChartTitle"),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(p.TextMuted),
                VerticalAlignment = VerticalAlignment.Center
            });
            var legend = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            legend.Children.Add(CreateLegendBadge(LangManager.T("Read"), p.Accent));
            legend.Children.Add(CreateLegendBadge(LangManager.T("Write"), p.WriteAccent));
            chartHeader.Children.Add(legend);
            DockPanel.SetDock(chartHeader, Dock.Top);
            chartDock.Children.Add(chartHeader);
            _speedChart = new LiveSpeedChart();
            chartDock.Children.Add(_speedChart);
            chartCard.Child = chartDock;
            Grid.SetRow(chartCard, 4);
            rightGrid.Children.Add(chartCard);

            // Bottom Live Activity Split: Processes I/O + Live File Writes
            var actGrid = new Grid();
            actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            actGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var procCard = CreateCard();
            procCard.Padding = new Thickness(12, 10, 12, 10);
            var procDock = new DockPanel();
            var procTitle = new TextBlock
            {
                Text = LangManager.T("ProcIoHeader"),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(p.TextMuted),
                Margin = new Thickness(0, 0, 0, 6)
            };
            DockPanel.SetDock(procTitle, Dock.Top);
            procDock.Children.Add(procTitle);
            var procScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _procIoList = new StackPanel();
            procScroll.Content = _procIoList;
            procDock.Children.Add(procScroll);
            procCard.Child = procDock;
            Grid.SetColumn(procCard, 0);
            actGrid.Children.Add(procCard);

            var fileCard = CreateCard();
            fileCard.Padding = new Thickness(12, 10, 12, 10);
            var fileDock = new DockPanel();
            _fileWatchTitle = new TextBlock
            {
                Text = string.Format(LangManager.T("FileWatchHeader"), ""),
                FontSize = 10,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(p.TextMuted),
                Margin = new Thickness(0, 0, 0, 6)
            };
            DockPanel.SetDock(_fileWatchTitle, Dock.Top);
            fileDock.Children.Add(_fileWatchTitle);
            var fileScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _fileActivityList = new StackPanel();
            fileScroll.Content = _fileActivityList;
            fileDock.Children.Add(fileScroll);
            fileCard.Child = fileDock;
            Grid.SetColumn(fileCard, 2);
            actGrid.Children.Add(fileCard);

            Grid.SetRow(actGrid, 6);
            rightGrid.Children.Add(actGrid);

            Grid.SetColumn(rightGrid, 2);
            grid.Children.Add(rightGrid);
            return grid;
        }

        private Grid BuildRamView()
        {
            var p = ThemeManager.Current;
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(190) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var topCard = CreateCard();
            topCard.Padding = new Thickness(18);
            var topGrid = new Grid();
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(200) });
            topGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _ramRing = new HealthRingControl();
            Grid.SetColumn(_ramRing, 0);
            topGrid.Children.Add(_ramRing);

            var infoStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) };
            infoStack.Children.Add(new TextBlock
            {
                Text = LangManager.T("RamHeader"),
                FontSize = 11,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(p.Accent),
                Margin = new Thickness(0, 0, 0, 8)
            });
            _ramUsedText = new TextBlock { Text = "--", FontSize = 17, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(p.TextPrimary), Margin = new Thickness(0, 0, 0, 5) };
            _ramAvailText = new TextBlock { Text = "--", FontSize = 13.5, Foreground = new SolidColorBrush(p.Green), Margin = new Thickness(0, 0, 0, 4) };
            _ramTotalText = new TextBlock { Text = "--", FontSize = 12.5, Foreground = new SolidColorBrush(p.TextMuted) };
            infoStack.Children.Add(_ramUsedText);
            infoStack.Children.Add(_ramAvailText);
            infoStack.Children.Add(_ramTotalText);
            Grid.SetColumn(infoStack, 1);
            topGrid.Children.Add(infoStack);

            topCard.Child = topGrid;
            Grid.SetRow(topCard, 0);
            grid.Children.Add(topCard);

            var procCard = CreateCard();
            procCard.Padding = new Thickness(14);
            var dock = new DockPanel();
            var title = new TextBlock
            {
                Text = LangManager.T("RamTopProcs"),
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(p.TextMuted),
                Margin = new Thickness(0, 0, 0, 10)
            };
            DockPanel.SetDock(title, Dock.Top);
            dock.Children.Add(title);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _ramProcessList = new StackPanel();
            scroll.Content = _ramProcessList;
            dock.Children.Add(scroll);

            procCard.Child = dock;
            Grid.SetRow(procCard, 2);
            grid.Children.Add(procCard);
            return grid;
        }

        private Grid BuildAnalyzerView()
        {
            var p = ThemeManager.Current;
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(12) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var ctrlCard = CreateCard();
            ctrlCard.Padding = new Thickness(14, 12, 14, 12);
            var ctrlStack = new StackPanel();

            var row1 = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 10) };
            row1.Children.Add(new TextBlock
            {
                Text = LangManager.T("DriveForAnalysis"),
                FontSize = 12.5,
                Foreground = new SolidColorBrush(p.TextPrimary),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            });

            _analyzerDriveCombo = new ComboBox { Width = 170, Height = 30, FontSize = 12.5, Margin = new Thickness(0, 0, 12, 0) };
            row1.Children.Add(_analyzerDriveCombo);

            _btnStartAnalyze = CreateStyledButton(LangManager.T("StartAnalysis"), p.Accent, Colors.White, p.Accent, new Thickness(14, 6, 14, 6), 12.5);
            _btnStartAnalyze.FontWeight = FontWeights.SemiBold;
            _btnStartAnalyze.Click += delegate { StartAnalysis(); };
            row1.Children.Add(_btnStartAnalyze);

            _btnStopAnalyze = CreateStyledButton(LangManager.T("StopAnalysis"), p.BgSubCard, p.TextPrimary, p.Border, new Thickness(12, 6, 12, 6), 12);
            _btnStopAnalyze.Margin = new Thickness(8, 0, 0, 0);
            _btnStopAnalyze.IsEnabled = false;
            _btnStopAnalyze.Click += delegate { if (_analyzeCts != null) _analyzeCts.Cancel(); };
            row1.Children.Add(_btnStopAnalyze);

            ctrlStack.Children.Add(row1);

            _analyzeProgress = new ProgressBar
            {
                Height = 5,
                Minimum = 0,
                Maximum = 100,
                Value = 0,
                Background = new SolidColorBrush(p.Track),
                Foreground = new SolidColorBrush(p.Accent),
                BorderThickness = new Thickness(0)
            };
            _analyzeStatusText = new TextBlock
            {
                Text = LangManager.T("AnalysisHint"),
                FontSize = 11.5,
                Foreground = new SolidColorBrush(p.TextMuted),
                Margin = new Thickness(0, 6, 0, 0)
            };
            ctrlStack.Children.Add(_analyzeProgress);
            ctrlStack.Children.Add(_analyzeStatusText);
            ctrlCard.Child = ctrlStack;
            Grid.SetRow(ctrlCard, 0);
            grid.Children.Add(ctrlCard);

            var resGrid = new Grid();
            resGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            resGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(12) });
            resGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var appsCard = CreateCard();
            appsCard.Padding = new Thickness(14);
            var appsDock = new DockPanel();
            var appsTitle = new TextBlock
            {
                Text = LangManager.T("HeavyAppsHeader"),
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(p.TextMuted),
                Margin = new Thickness(0, 0, 0, 10)
            };
            DockPanel.SetDock(appsTitle, Dock.Top);
            appsDock.Children.Add(appsTitle);
            var appsScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _heavyAppsPanel = new StackPanel();
            appsScroll.Content = _heavyAppsPanel;
            appsDock.Children.Add(appsScroll);
            appsCard.Child = appsDock;
            Grid.SetColumn(appsCard, 0);
            resGrid.Children.Add(appsCard);

            var foldersCard = CreateCard();
            foldersCard.Padding = new Thickness(14);
            var foldersDock = new DockPanel();
            var foldersTitle = new TextBlock
            {
                Text = LangManager.T("HeavyFoldersHeader"),
                FontSize = 10.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(p.TextMuted),
                Margin = new Thickness(0, 0, 0, 10)
            };
            DockPanel.SetDock(foldersTitle, Dock.Top);
            foldersDock.Children.Add(foldersTitle);
            var foldersScroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            _heavyFoldersPanel = new StackPanel();
            foldersScroll.Content = _heavyFoldersPanel;
            foldersDock.Children.Add(foldersScroll);
            foldersCard.Child = foldersDock;
            Grid.SetColumn(foldersCard, 2);
            resGrid.Children.Add(foldersCard);

            Grid.SetRow(resGrid, 2);
            grid.Children.Add(resGrid);
            return grid;
        }

        private Grid BuildVersionsView()
        {
            var p = ThemeManager.Current;
            var grid = new Grid();
            var card = CreateCard();
            card.Padding = new Thickness(20);
            var dock = new DockPanel();

            var headerStack = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };
            headerStack.Children.Add(new TextBlock
            {
                Text = LangManager.T("VersionsHeader"),
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(p.Accent)
            });
            headerStack.Children.Add(new TextBlock
            {
                Text = string.Format(LangManager.T("CurrentBuild"),
                    AppVersion.Current,
                    AppVersion.BuildDate,
                    AppVersion.Author,
                    IsAdministrator() ? LangManager.T("AdminMode") : LangManager.T("UserMode")),
                FontSize = 12.5,
                Foreground = new SolidColorBrush(p.TextPrimary),
                Margin = new Thickness(0, 4, 0, 0)
            });
            DockPanel.SetDock(headerStack, Dock.Top);
            dock.Children.Add(headerStack);

            // Updater Box
            var updBox = new Border
            {
                Background = new SolidColorBrush(p.BgSubCard),
                BorderBrush = new SolidColorBrush(p.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(14, 12, 14, 12),
                Margin = new Thickness(0, 0, 0, 14)
            };
            var updStack = new StackPanel();
            updStack.Children.Add(new TextBlock
            {
                Text = LangManager.T("UpdaterTitle"),
                FontSize = 13.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(p.TextPrimary)
            });
            updStack.Children.Add(new TextBlock
            {
                Text = LangManager.T("UpdaterDesc"),
                FontSize = 11.5,
                Foreground = new SolidColorBrush(p.TextMuted),
                Margin = new Thickness(0, 2, 0, 10)
            });

            var updRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            updRow.Children.Add(new TextBlock
            {
                Text = LangManager.T("RepoLabel"),
                FontSize = 12,
                Foreground = new SolidColorBrush(p.TextMuted),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 8, 0)
            });
            updRow.Children.Add(new Border
            {
                Background = new SolidColorBrush(p.BgCard),
                BorderBrush = new SolidColorBrush(p.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 10, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = SettingsManager.UpdateRepo,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(p.TextPrimary)
                }
            });

            var btnOnlineUpd = CreateStyledButton(LangManager.T("CheckOnlineBtn"), p.Accent, Colors.White, p.Accent, new Thickness(12, 5, 12, 5), 12);
            btnOnlineUpd.Margin = new Thickness(0, 0, 8, 0);
            btnOnlineUpd.Click += delegate { CheckOnlineUpdate(); };
            updRow.Children.Add(btnOnlineUpd);

            var btnFileUpd = CreateStyledButton(LangManager.T("UpdateFromFileBtn"), p.BgCard, p.TextPrimary, p.Border, new Thickness(12, 5, 12, 5), 12);
            btnFileUpd.Click += delegate { UpdateFromLocalFile(); };
            updRow.Children.Add(btnFileUpd);

            updStack.Children.Add(updRow);

            _updateStatusText = new TextBlock
            {
                Text = "",
                FontSize = 11.5,
                Foreground = new SolidColorBrush(p.Accent),
                Margin = new Thickness(0, 8, 0, 0)
            };
            updStack.Children.Add(_updateStatusText);
            updBox.Child = updStack;
            DockPanel.SetDock(updBox, Dock.Top);
            dock.Children.Add(updBox);

            var scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            var list = new StackPanel();
            foreach (var v in AppVersion.GetHistory())
            {
                var item = new Border
                {
                    Background = new SolidColorBrush(p.BgSubCard),
                    BorderBrush = new SolidColorBrush(p.Border),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(14, 10, 14, 10),
                    Margin = new Thickness(0, 0, 0, 8)
                };
                var sp = new StackPanel();
                var top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 4) };
                top.Children.Add(new TextBlock
                {
                    Text = "v" + v.Version,
                    FontSize = 14,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(v.Version == AppVersion.Current ? p.Accent : p.TextPrimary)
                });
                top.Children.Add(new TextBlock
                {
                    Text = "  •  " + v.Date,
                    FontSize = 12,
                    Foreground = new SolidColorBrush(p.TextMuted),
                    VerticalAlignment = VerticalAlignment.Center
                });
                sp.Children.Add(top);
                sp.Children.Add(new TextBlock
                {
                    Text = v.Notes,
                    FontSize = 12.5,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = new SolidColorBrush(p.TextPrimary)
                });
                item.Child = sp;
                list.Children.Add(item);
            }
            scroll.Content = list;
            dock.Children.Add(scroll);

            card.Child = dock;
            grid.Children.Add(card);
            return grid;
        }

        private Grid BuildSettingsView()
        {
            var p = ThemeManager.Current;
            var grid = new Grid();
            var card = CreateCard();
            card.Padding = new Thickness(24);
            var stack = new StackPanel { MaxWidth = 680, HorizontalAlignment = HorizontalAlignment.Left };

            stack.Children.Add(new TextBlock
            {
                Text = LangManager.T("SettingsHeader"),
                FontSize = 12,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(p.Accent),
                Margin = new Thickness(0, 0, 0, 18)
            });

            // Language section (Order: English, 中文, Русский)
            var langBox = new Border
            {
                Background = new SolidColorBrush(p.BgSubCard),
                BorderBrush = new SolidColorBrush(p.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(16),
                Margin = new Thickness(0, 0, 0, 14)
            };
            var langStack = new StackPanel();
            langStack.Children.Add(new TextBlock
            {
                Text = LangManager.T("LanguageTitle"),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(p.TextPrimary)
            });
            langStack.Children.Add(new TextBlock
            {
                Text = LangManager.T("LanguageDesc"),
                FontSize = 12,
                Foreground = new SolidColorBrush(p.TextMuted),
                Margin = new Thickness(0, 3, 0, 12)
            });

            var langBtns = new StackPanel { Orientation = Orientation.Horizontal };
            var btnEn = CreateStyledButton("English",
                LangManager.Current == AppLanguage.En ? p.Accent : p.BgCard,
                LangManager.Current == AppLanguage.En ? Colors.White : p.TextPrimary,
                LangManager.Current == AppLanguage.En ? p.Accent : p.Border,
                new Thickness(16, 7, 16, 7), 12.5);
            btnEn.Margin = new Thickness(0, 0, 8, 0);
            btnEn.Click += delegate { SetLanguage(AppLanguage.En); };

            var btnZh = CreateStyledButton("中文",
                LangManager.Current == AppLanguage.Zh ? p.Accent : p.BgCard,
                LangManager.Current == AppLanguage.Zh ? Colors.White : p.TextPrimary,
                LangManager.Current == AppLanguage.Zh ? p.Accent : p.Border,
                new Thickness(16, 7, 16, 7), 12.5);
            btnZh.Margin = new Thickness(0, 0, 8, 0);
            btnZh.Click += delegate { SetLanguage(AppLanguage.Zh); };

            var btnRu = CreateStyledButton("Русский",
                LangManager.Current == AppLanguage.Ru ? p.Accent : p.BgCard,
                LangManager.Current == AppLanguage.Ru ? Colors.White : p.TextPrimary,
                LangManager.Current == AppLanguage.Ru ? p.Accent : p.Border,
                new Thickness(16, 7, 16, 7), 12.5);
            btnRu.Click += delegate { SetLanguage(AppLanguage.Ru); };

            langBtns.Children.Add(btnEn);
            langBtns.Children.Add(btnZh);
            langBtns.Children.Add(btnRu);
            langStack.Children.Add(langBtns);
            langBox.Child = langStack;
            stack.Children.Add(langBox);

            // Theme section
            var themeBox = new Border
            {
                Background = new SolidColorBrush(p.BgSubCard),
                BorderBrush = new SolidColorBrush(p.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(16)
            };
            var themeStack = new StackPanel();
            themeStack.Children.Add(new TextBlock
            {
                Text = LangManager.T("ThemeTitle"),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(p.TextPrimary)
            });
            themeStack.Children.Add(new TextBlock
            {
                Text = LangManager.T("ThemeDesc"),
                FontSize = 12,
                Foreground = new SolidColorBrush(p.TextMuted),
                Margin = new Thickness(0, 3, 0, 12)
            });
            var themeBtns = new StackPanel { Orientation = Orientation.Horizontal };
            var btnDark = CreateStyledButton(LangManager.T("DarkBtn"),
                p.IsDark ? p.Accent : p.BgCard,
                p.IsDark ? Colors.White : p.TextPrimary,
                p.IsDark ? p.Accent : p.Border,
                new Thickness(16, 7, 16, 7), 12.5);
            btnDark.Margin = new Thickness(0, 0, 8, 0);
            btnDark.Click += delegate { if (!ThemeManager.Current.IsDark) ToggleTheme(); };

            var btnLight = CreateStyledButton(LangManager.T("LightBtn"),
                !p.IsDark ? p.Accent : p.BgCard,
                !p.IsDark ? Colors.White : p.TextPrimary,
                !p.IsDark ? p.Accent : p.Border,
                new Thickness(16, 7, 16, 7), 12.5);
            btnLight.Click += delegate { if (ThemeManager.Current.IsDark) ToggleTheme(); };

            themeBtns.Children.Add(btnDark);
            themeBtns.Children.Add(btnLight);
            themeStack.Children.Add(themeBtns);
            themeBox.Child = themeStack;
            stack.Children.Add(themeBox);

            card.Child = stack;
            grid.Children.Add(card);
            return grid;
        }

        private Border BuildFooter()
        {
            var p = ThemeManager.Current;
            var footer = new Border
            {
                Background = new SolidColorBrush(p.BgHeader),
                BorderBrush = new SolidColorBrush(p.Border),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(16, 0, 16, 0)
            };
            var grid = new Grid();
            grid.Children.Add(new TextBlock
            {
                Text = string.Format(LangManager.T("FooterLeft"),
                    AppVersion.Author,
                    AppVersion.Current,
                    IsAdministrator() ? LangManager.T("AdminMode") : LangManager.T("UserMode")),
                FontSize = 11,
                Foreground = new SolidColorBrush(p.TextMuted),
                VerticalAlignment = VerticalAlignment.Center
            });
            _footerSummary = new TextBlock
            {
                Text = LangManager.T("InitTelemetry"),
                FontSize = 11,
                Foreground = new SolidColorBrush(p.TextMuted),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            grid.Children.Add(_footerSummary);
            footer.Child = grid;
            return footer;
        }

        private async void OnWindowLoaded(object sender, RoutedEventArgs e)
        {
            _heroTitle.Text = LangManager.T("ScanningDisks");
            _heroSubtitle.Text = LangManager.T("ReadingWmi");

            var discovered = await Task.Run(delegate
            {
                return _telemetry.DiscoverDisks();
            });

            _disks = discovered ?? new List<DiskInfo>();
            PopulateDiskList();
            UpdateRamUI(true);

            _liveTimer.Start();
            _ramTimer.Start();

            CheckUpdateSilently();
        }

        private void PopulateDiskList()
        {
            _diskListPanel.Children.Clear();
            _diskCardBorders.Clear();
            _diskCardSpeeds.Clear();
            _diskCardDots.Clear();
            _analyzerDriveCombo.Items.Clear();

            long totalAllBytes = 0;
            long freeAllBytes = 0;
            foreach (var d in _disks)
            {
                totalAllBytes += d.TotalBytes;
                freeAllBytes += d.FreeBytes;
                _analyzerDriveCombo.Items.Add(d.DriveLetter + " (" + d.VolumeLabel + ")");
                _diskListPanel.Children.Add(CreateDiskSidebarCard(d));
            }

            if (_totalStorageText != null)
            {
                _totalStorageText.Text = LangManager.T("TotalLabel") + FormatHelper.FormatBytes(totalAllBytes);
                _totalStorageText.ToolTip = string.Format(LangManager.T("TotalTooltip"),
                    FormatHelper.FormatBytes(totalAllBytes),
                    FormatHelper.FormatBytes(freeAllBytes));
            }

            if (_analyzerDriveCombo.Items.Count > 0)
                _analyzerDriveCombo.SelectedIndex = 0;

            if (_disks.Count > 0)
                SelectDisk(_disks[0]);
        }

        private Border CreateDiskSidebarCard(DiskInfo disk)
        {
            var p = ThemeManager.Current;
            var border = new Border
            {
                Background = new SolidColorBrush(p.BgSubCard),
                BorderBrush = new SolidColorBrush(p.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 8, 10, 8),
                Margin = new Thickness(0, 0, 0, 7),
                Cursor = Cursors.Hand
            };

            var stack = new StackPanel();
            var topRow = new Grid();
            topRow.Children.Add(new TextBlock
            {
                Text = disk.DriveLetter + "  " + disk.VolumeLabel,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(p.TextPrimary),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 68, 0)
            });

            Color hCol = p.TextMuted;
            string badgeTxt = disk.MediaType;
            if (disk.HealthPercent.HasValue)
            {
                hCol = disk.HealthPercent.Value >= 85 ? p.Green : (disk.HealthPercent.Value >= 60 ? p.Amber : p.Red);
                badgeTxt = disk.MediaType + " " + disk.HealthPercent.Value + "%";
            }

            topRow.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(28, hCol.R, hCol.G, hCol.B)),
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(5, 1, 5, 1),
                HorizontalAlignment = HorizontalAlignment.Right,
                Child = new TextBlock
                {
                    Text = badgeTxt,
                    FontSize = 10,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(hCol)
                }
            });
            stack.Children.Add(topRow);

            var capTrack = new Border
            {
                Height = 4,
                Background = new SolidColorBrush(p.Track),
                CornerRadius = new CornerRadius(2),
                Margin = new Thickness(0, 7, 0, 5)
            };
            var capFill = new Border
            {
                Height = 4,
                HorizontalAlignment = HorizontalAlignment.Left,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(p.Accent),
                Width = 0
            };
            capTrack.Child = capFill;
            stack.Children.Add(capTrack);
            AnimateWidth(capFill, Math.Max(4, 210 * (disk.UsedPercent / 100.0)), 450);

            var botRow = new Grid();
            botRow.Children.Add(new TextBlock
            {
                Text = FormatHelper.FormatBytes(disk.FreeBytes) + LangManager.T("FreeShort"),
                FontSize = 10.5,
                Foreground = new SolidColorBrush(p.TextMuted)
            });

            var rightBot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            var actDot = new Ellipse
            {
                Width = 6,
                Height = 6,
                Fill = new SolidColorBrush(p.Track),
                Margin = new Thickness(0, 0, 5, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            var speedTxt = new TextBlock
            {
                Text = "0 КБ/с",
                FontSize = 10.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(p.Accent)
            };
            rightBot.Children.Add(actDot);
            rightBot.Children.Add(speedTxt);
            botRow.Children.Add(rightBot);
            stack.Children.Add(botRow);

            border.Child = stack;
            border.MouseEnter += delegate
            {
                if (_selectedDisk == null || _selectedDisk.DriveLetter != disk.DriveLetter)
                    border.Background = new SolidColorBrush(p.BgHover);
            };
            border.MouseLeave += delegate
            {
                if (_selectedDisk == null || _selectedDisk.DriveLetter != disk.DriveLetter)
                    border.Background = new SolidColorBrush(p.BgSubCard);
            };
            border.MouseLeftButtonDown += delegate { SelectDisk(disk); };

            _diskCardBorders[disk.DriveLetter] = border;
            _diskCardSpeeds[disk.DriveLetter] = speedTxt;
            _diskCardDots[disk.DriveLetter] = actDot;
            return border;
        }

        private void SelectDisk(DiskInfo disk)
        {
            var p = ThemeManager.Current;
            _selectedDisk = disk;
            foreach (var kv in _diskCardBorders)
            {
                bool active = kv.Key == disk.DriveLetter;
                kv.Value.BorderBrush = new SolidColorBrush(active ? p.Accent : p.Border);
                kv.Value.Background = new SolidColorBrush(active ? p.BgHover : p.BgSubCard);
            }
            _telemetry.StartWatchingDrive(disk.DriveLetter);
            _fileWatchTitle.Text = string.Format(LangManager.T("FileWatchHeader"), disk.DriveLetter);
            UpdateSelectedDiskUI();
            UpdateFileActivityUI();
        }

        private void OnLiveTick(object sender, EventArgs e)
        {
            _telemetry.UpdateLiveDiskTelemetry(_disks);

            double totalR = 0, totalW = 0;
            foreach (var d in _disks)
            {
                totalR += d.ReadBytesPerSec;
                totalW += d.WriteBytesPerSec;
                TextBlock sp;
                if (_diskCardSpeeds.TryGetValue(d.DriveLetter, out sp))
                {
                    double sum = d.ReadBytesPerSec + d.WriteBytesPerSec;
                    sp.Text = sum > 1024 ? FormatHelper.FormatSpeed(sum) : "0 КБ/с";
                    Ellipse dot;
                    if (_diskCardDots.TryGetValue(d.DriveLetter, out dot))
                    {
                        var p = ThemeManager.Current;
                        dot.Fill = new SolidColorBrush(sum > 4096 ? (d.WriteBytesPerSec > d.ReadBytesPerSec ? p.WriteAccent : p.Accent) : p.Track);
                    }
                }
            }

            if (_activeTab == 0 && _selectedDisk != null)
            {
                UpdateSelectedDiskUI();
                UpdateProcessIoUI();
                UpdateFileActivityUI();
            }

            var ram = _telemetry.GetRamInfo(false);
            _footerSummary.Text = string.Format(LangManager.T("FooterSummary"),
                FormatHelper.FormatBytes(ram.UsedBytes),
                FormatHelper.FormatBytes(ram.TotalBytes),
                ram.UsedPercent,
                FormatHelper.FormatSpeed(totalR),
                FormatHelper.FormatSpeed(totalW));
        }

        private void OnRamTick(object sender, EventArgs e)
        {
            if (_activeTab == 1)
                UpdateRamUI(true);
        }

        private void UpdateSelectedDiskUI()
        {
            var d = _selectedDisk;
            if (d == null) return;
            var p = ThemeManager.Current;

            _heroTitle.Text = LangManager.T("DiskPrefix") + d.DriveLetter + " (" + d.VolumeLabel + ")";
            _heroSubtitle.Text = string.Format("{0}  •  {1} ({2})  •  {3}", d.PhysicalModel, d.MediaType, d.BusType, d.FileSystem);
            _heroSpace.Text = string.Format(LangManager.T("FreeOfUsed"),
                FormatHelper.FormatBytes(d.FreeBytes),
                FormatHelper.FormatBytes(d.TotalBytes),
                d.UsedPercent);
            if (_heroCapFill != null)
            {
                double maxW = Math.Max(200, ActualWidth - 360);
                _heroCapFill.Width = Math.Max(4, maxW * (d.UsedPercent / 100.0));
            }

            var smartParts = new List<string>();
            smartParts.Add(LangManager.T("TempLabel") + (d.TemperatureC.HasValue ? (d.TemperatureC.Value + " °C") : LangManager.T("NA")));
            if (d.PowerOnHours.HasValue) smartParts.Add(string.Format(LangManager.T("HoursLabel"), d.PowerOnHours.Value));
            if (d.WearPercent.HasValue) smartParts.Add(string.Format(LangManager.T("WearLabel"), d.WearPercent.Value));
            if (d.ReallocatedSectors.HasValue) smartParts.Add(string.Format(LangManager.T("ReallocLabel"), d.ReallocatedSectors.Value));
            _heroSmartDetails.Text = string.Join("  •  ", smartParts);

            _speedGauge.SetSpeed(d.ReadBytesPerSec + d.WriteBytesPerSec, LangManager.T("IoSpeedTitle"));

            _healthRing.SetValue(d.HealthPercent, d.HasSmartData ? LangManager.T("SmartLabel") : LangManager.T("NoSmartLabel"), null);
            Color hCol = p.TextMuted;
            string stateTxt = LangManager.T("HealthNoData");
            if (d.HealthPercent.HasValue)
            {
                hCol = d.HealthPercent.Value >= 85 ? p.Green : (d.HealthPercent.Value >= 60 ? p.Amber : p.Red);
                stateTxt = d.HealthPercent.Value >= 90 ? LangManager.T("HealthExcellent")
                    : (d.HealthPercent.Value >= 70 ? LangManager.T("HealthGood")
                    : (d.HealthPercent.Value >= 45 ? LangManager.T("HealthWarning") : LangManager.T("HealthCritical")));
            }
            _healthDescText.Text = LangManager.T("HealthState") + stateTxt;
            _healthDescText.Foreground = new SolidColorBrush(hCol);
            _healthSourceText.Text = LangManager.T("SourceLabel") + d.HealthSource;

            _statReadText.Text = FormatHelper.FormatSpeed(d.ReadBytesPerSec);
            _statWriteText.Text = FormatHelper.FormatSpeed(d.WriteBytesPerSec);
            _statActiveText.Text = string.Format("{0:F0}%", d.ActivePercent);
            _statQueueText.Text = string.Format("{0:F2}", d.QueueLength);

            _speedChart.UpdateData(d.ReadHistory, d.WriteHistory);
        }

        private void UpdateProcessIoUI()
        {
            var p = ThemeManager.Current;
            var list = _telemetry.GetActiveDiskProcesses();
            _procIoList.Children.Clear();

            if (list.Count == 0)
            {
                _procIoList.Children.Add(new TextBlock
                {
                    Text = LangManager.T("NoProcIo"),
                    FontSize = 11.5,
                    Foreground = new SolidColorBrush(p.TextMuted),
                    Margin = new Thickness(2, 4, 2, 4)
                });
                return;
            }

            double maxIo = list.Count > 0 ? Math.Max(1024.0, list[0].TotalBytesPerSec) : 1024.0;
            foreach (var proc in list)
            {
                var itemCard = new Border
                {
                    Background = new SolidColorBrush(p.BgSubCard),
                    CornerRadius = new CornerRadius(4),
                    Padding = new Thickness(8, 4, 8, 4),
                    Margin = new Thickness(0, 0, 0, 4)
                };
                var stack = new StackPanel();
                var row = new Grid();
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var nameTxt = new TextBlock
                {
                    Text = string.Format("{0} (PID {1})", proc.Name, proc.Pid),
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(p.TextPrimary),
                    TextTrimming = TextTrimming.CharacterEllipsis
                };
                Grid.SetColumn(nameTxt, 0);
                row.Children.Add(nameTxt);

                Color ioCol = proc.WriteBytesPerSec > proc.ReadBytesPerSec ? p.WriteAccent : p.Accent;
                var ioTxt = new TextBlock
                {
                    Text = string.Format("{0}{1}  |  {2}{3}",
                        LangManager.T("ReadShort"),
                        FormatHelper.FormatSpeed(proc.ReadBytesPerSec),
                        LangManager.T("WriteShort"),
                        FormatHelper.FormatSpeed(proc.WriteBytesPerSec)),
                    FontSize = 11,
                    Foreground = new SolidColorBrush(ioCol),
                    Margin = new Thickness(8, 0, 0, 0)
                };
                Grid.SetColumn(ioTxt, 1);
                row.Children.Add(ioTxt);
                stack.Children.Add(row);

                var track = new Border { Height = 2.5, Background = new SolidColorBrush(p.Track), CornerRadius = new CornerRadius(1.5), Margin = new Thickness(0, 3, 0, 0) };
                var fill = new Border
                {
                    Height = 2.5,
                    HorizontalAlignment = HorizontalAlignment.Left,
                    CornerRadius = new CornerRadius(1.5),
                    Background = new SolidColorBrush(ioCol),
                    Width = Math.Max(4, 340 * Math.Min(1.0, proc.TotalBytesPerSec / maxIo))
                };
                track.Child = fill;
                stack.Children.Add(track);

                itemCard.Child = stack;
                _procIoList.Children.Add(itemCard);
            }
        }

        private void UpdateFileActivityUI()
        {
            var p = ThemeManager.Current;
            var items = _telemetry.GetRecentFileActivity();
            _fileActivityList.Children.Clear();

            if (items.Count == 0)
            {
                _fileActivityList.Children.Add(new TextBlock
                {
                    Text = LangManager.T("WaitingFileWrites"),
                    FontSize = 11.5,
                    Foreground = new SolidColorBrush(p.TextMuted),
                    Margin = new Thickness(2, 4, 2, 4)
                });
                return;
            }

            foreach (var item in items)
            {
                var row = new Grid { Margin = new Thickness(0, 0, 0, 4) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

                row.Children.Add(new TextBlock
                {
                    Text = item.TimeStr,
                    FontSize = 10.5,
                    Foreground = new SolidColorBrush(p.TextMuted)
                });

                string actDisplay = item.Action == "Запись" ? LangManager.T("ActWrite")
                    : (item.Action == "Создан" ? LangManager.T("ActCreate")
                    : (item.Action == "Удалён" ? LangManager.T("ActDelete") : LangManager.T("ActRename")));
                var actTxt = new TextBlock
                {
                    Text = actDisplay,
                    FontSize = 10.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = new SolidColorBrush(item.Action == "Запись" || item.Action == "Создан" ? p.WriteAccent : p.TextMuted)
                };
                Grid.SetColumn(actTxt, 1);
                row.Children.Add(actTxt);

                var pathTxt = new TextBlock
                {
                    Text = item.FilePath,
                    FontSize = 11,
                    Foreground = new SolidColorBrush(p.TextPrimary),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    ToolTip = item.FilePath
                };
                Grid.SetColumn(pathTxt, 2);
                row.Children.Add(pathTxt);

                _fileActivityList.Children.Add(row);
            }
        }

        private void UpdateRamUI(bool withProcesses)
        {
            var p = ThemeManager.Current;
            var ram = _telemetry.GetRamInfo(withProcesses);
            _ramRing.SetValue(ram.UsedPercent, LangManager.T("RamUsedRing"), ram.UsedPercent > 85 ? p.Red : p.Accent);
            _ramUsedText.Text = string.Format(LangManager.T("RamUsed"), FormatHelper.FormatBytes(ram.UsedBytes), ram.UsedPercent);
            _ramAvailText.Text = LangManager.T("RamAvail") + FormatHelper.FormatBytes(ram.AvailableBytes);
            _ramTotalText.Text = LangManager.T("RamTotal") + FormatHelper.FormatBytes(ram.TotalBytes);

            if (withProcesses && ram.TopProcesses != null)
            {
                bool firstLoad = _ramProcessList.Children.Count == 0;
                _ramProcessList.Children.Clear();
                long maxWs = ram.TopProcesses.Count > 0 ? Math.Max(1, ram.TopProcesses[0].WorkingSetBytes) : 1;
                foreach (var proc in ram.TopProcesses)
                {
                    _ramProcessList.Children.Add(CreateResultRow(
                        proc.Name,
                        "PID: " + proc.Pid,
                        FormatHelper.FormatBytes(proc.WorkingSetBytes),
                        (double)proc.WorkingSetBytes / maxWs,
                        p.Accent,
                        null,
                        firstLoad));
                }
            }
        }

        private async void StartAnalysis()
        {
            if (_analyzerDriveCombo.SelectedItem == null) return;
            string sel = _analyzerDriveCombo.SelectedItem.ToString();
            string driveLetter = sel.Substring(0, 2);

            _btnStartAnalyze.IsEnabled = false;
            _btnStopAnalyze.IsEnabled = true;
            _heavyAppsPanel.Children.Clear();
            _heavyFoldersPanel.Children.Clear();
            _analyzeProgress.Value = 0;

            _analyzeCts = new CancellationTokenSource();
            var ct = _analyzeCts.Token;

            var progress = new Progress<AnalysisProgress>(delegate(AnalysisProgress pr)
            {
                _analyzeProgress.Value = pr.Percent;
                _analyzeStatusText.Text = pr.StatusText;
            });

            try
            {
                var result = await Task.Run(delegate
                {
                    return _analyzer.Analyze(driveLetter, delegate(AnalysisProgress pr)
                    {
                        ((IProgress<AnalysisProgress>)progress).Report(pr);
                    }, ct);
                });
                RenderAnalysisResults(result);
            }
            catch (Exception ex)
            {
                _analyzeStatusText.Text = "Ошибка: " + ex.Message;
            }
            finally
            {
                _btnStartAnalyze.IsEnabled = true;
                _btnStopAnalyze.IsEnabled = false;
            }
        }

        private void RenderAnalysisResults(AnalysisResult res)
        {
            var p = ThemeManager.Current;
            _heavyAppsPanel.Children.Clear();
            _heavyFoldersPanel.Children.Clear();

            if (res.HeavyApps.Count == 0)
            {
                _heavyAppsPanel.Children.Add(new TextBlock { Text = LangManager.T("NoAppsFound"), Foreground = new SolidColorBrush(p.TextMuted), Margin = new Thickness(4) });
            }
            else
            {
                long maxApp = Math.Max(1, res.HeavyApps[0].SizeBytes);
                foreach (var app in res.HeavyApps)
                {
                    _heavyAppsPanel.Children.Add(CreateResultRow(
                        app.Name,
                        app.Publisher + "  •  " + app.Category,
                        FormatHelper.FormatBytes(app.SizeBytes),
                        (double)app.SizeBytes / maxApp,
                        p.Accent,
                        app.Location,
                        true));
                }
            }

            if (res.HeavyFolders.Count == 0)
            {
                _heavyFoldersPanel.Children.Add(new TextBlock { Text = LangManager.T("NoFoldersFound"), Foreground = new SolidColorBrush(p.TextMuted), Margin = new Thickness(4) });
            }
            else
            {
                long maxFold = Math.Max(1, res.HeavyFolders[0].SizeBytes);
                foreach (var fld in res.HeavyFolders)
                {
                    _heavyFoldersPanel.Children.Add(CreateResultRow(
                        fld.Name,
                        string.Format(LangManager.T("FilesCount"), fld.FullPath, fld.FileCount),
                        FormatHelper.FormatBytes(fld.SizeBytes),
                        (double)fld.SizeBytes / maxFold,
                        p.WriteAccent,
                        fld.FullPath,
                        true));
                }
            }
        }

        private Border CreateResultRow(string title, string sub, string sizeText, double ratio, Color barCol, string openPath, bool animateBar)
        {
            var p = ThemeManager.Current;
            var card = new Border
            {
                Background = new SolidColorBrush(p.BgSubCard),
                BorderBrush = new SolidColorBrush(p.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 0, 0, 6)
            };

            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel();
            left.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(p.TextPrimary),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            left.Children.Add(new TextBlock
            {
                Text = sub,
                FontSize = 10.5,
                Foreground = new SolidColorBrush(p.TextMuted),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 1, 0, 5)
            });

            double clamped = Math.Max(0.01, Math.Min(1.0, ratio));
            var track = new Border
            {
                Height = 4,
                Background = new SolidColorBrush(p.Track),
                CornerRadius = new CornerRadius(2),
                HorizontalAlignment = HorizontalAlignment.Stretch
            };
            var barGrid = new Grid();
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(clamped, GridUnitType.Star) });
            barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.0 - clamped, GridUnitType.Star) });

            var fill = new Border
            {
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Background = new SolidColorBrush(barCol),
                RenderTransformOrigin = new Point(0, 0.5)
            };
            if (animateBar)
            {
                var st = new ScaleTransform(0, 1);
                fill.RenderTransform = st;
                st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(350))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });
            }
            Grid.SetColumn(fill, 0);
            barGrid.Children.Add(fill);
            track.Child = barGrid;
            left.Children.Add(track);

            Grid.SetColumn(left, 0);
            grid.Children.Add(left);

            var right = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            right.Children.Add(new TextBlock
            {
                Text = sizeText,
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(p.TextPrimary),
                VerticalAlignment = VerticalAlignment.Center
            });

            if (!string.IsNullOrEmpty(openPath) && Directory.Exists(openPath))
            {
                var openBtn = CreateStyledButton(LangManager.T("OpenBtn"), p.BgHover, p.TextPrimary, p.Border, new Thickness(8, 3, 8, 3), 11);
                openBtn.Margin = new Thickness(8, 0, 0, 0);
                string target = openPath;
                openBtn.Click += delegate { try { Process.Start("explorer.exe", target); } catch { } };
                right.Children.Add(openBtn);
            }

            Grid.SetColumn(right, 1);
            grid.Children.Add(right);
            card.Child = grid;
            return card;
        }

        private void SwitchTab(int idx)
        {
            _activeTab = idx;
            _viewDisks.Visibility = idx == 0 ? Visibility.Visible : Visibility.Collapsed;
            _viewRam.Visibility = idx == 1 ? Visibility.Visible : Visibility.Collapsed;
            _viewAnalyzer.Visibility = idx == 2 ? Visibility.Visible : Visibility.Collapsed;
            _viewSettings.Visibility = idx == 3 ? Visibility.Visible : Visibility.Collapsed;
            _viewVersions.Visibility = idx == 4 ? Visibility.Visible : Visibility.Collapsed;

            StyleNavButton(_tabBtnDisks, idx == 0);
            StyleNavButton(_tabBtnRam, idx == 1);
            StyleNavButton(_tabBtnAnalyzer, idx == 2);
            StyleNavButton(_tabBtnSettings, idx == 3);
            StyleNavButton(_tabBtnVersions, idx == 4);

            FrameworkElement activeView = idx == 0 ? _viewDisks : (idx == 1 ? _viewRam : (idx == 2 ? _viewAnalyzer : (idx == 3 ? _viewSettings : _viewVersions)));
            AnimateViewEntrance(activeView);

            if (idx == 1) UpdateRamUI(true);
        }

        private Border BuildUpdateBanner()
        {
            var p = ThemeManager.Current;
            var banner = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(26, p.Accent.R, p.Accent.G, p.Accent.B)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(90, p.Accent.R, p.Accent.G, p.Accent.B)),
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(16, 6, 16, 6),
                Visibility = Visibility.Collapsed
            };
            var grid = new Grid();
            _updateBannerText = new TextBlock
            {
                Text = "",
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(p.TextPrimary),
                VerticalAlignment = VerticalAlignment.Center
            };
            grid.Children.Add(_updateBannerText);

            var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var btnNow = CreateStyledButton(LangManager.T("UpdateNowBtn"), p.Accent, Colors.White, p.Accent, new Thickness(10, 3, 10, 3), 11.5);
            btnNow.Margin = new Thickness(0, 0, 6, 0);
            btnNow.Click += delegate { DownloadAndApplyPendingUpdate(); };
            var btnDismiss = CreateStyledButton(LangManager.T("DismissBtn"), p.BgSubCard, p.TextMuted, p.Border, new Thickness(10, 3, 10, 3), 11.5);
            btnDismiss.Click += delegate { _updateBanner.Visibility = Visibility.Collapsed; };
            btns.Children.Add(btnNow);
            btns.Children.Add(btnDismiss);
            grid.Children.Add(btns);

            banner.Child = grid;
            return banner;
        }

        private async void CheckUpdateSilently()
        {
            try
            {
                string repo = SettingsManager.UpdateRepo;
                if (string.IsNullOrEmpty(repo)) return;

                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                string apiUrl = "https://api.github.com/repos/" + repo + "/releases/latest";
                string json = await Task.Run(delegate
                {
                    using (var wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "KDiskAnalyser/" + AppVersion.Current);
                        return wc.DownloadString(apiUrl);
                    }
                });

                SettingsManager.LastUpdateCheckUtc = DateTime.UtcNow;
                SettingsManager.Save();

                var tagMatch = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([^\"]+)\"");
                var exeMatch = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+/KDiskAnalyser\\.exe)\"", RegexOptions.IgnoreCase);
                if (!exeMatch.Success)
                    exeMatch = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+\\.exe)\"", RegexOptions.IgnoreCase);
                if (!tagMatch.Success || !exeMatch.Success) return;

                string remoteVerStr = tagMatch.Groups[1].Value.Trim();
                Version remoteVer, localVer;
                if (Version.TryParse(remoteVerStr, out remoteVer) && Version.TryParse(AppVersion.Current, out localVer) && remoteVer > localVer)
                {
                    _pendingUpdateUrl = exeMatch.Groups[1].Value;
                    _updateBannerText.Text = string.Format(LangManager.T("UpdateBannerText"), remoteVerStr);
                    _updateBanner.Visibility = Visibility.Visible;
                }
            }
            catch { }
        }

        private async void DownloadAndApplyPendingUpdate()
        {
            if (string.IsNullOrEmpty(_pendingUpdateUrl)) return;
            try
            {
                _updateBannerText.Text = LangManager.T("CheckingUpdate");
                string tempExe = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "KDiskAnalyser_update.exe");
                string url = _pendingUpdateUrl;
                await Task.Run(delegate
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                    using (var wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "KDiskAnalyser/" + AppVersion.Current);
                        wc.DownloadFile(url, tempExe);
                    }
                });
                ApplyExeUpdate(tempExe);
            }
            catch (Exception ex)
            {
                _updateBannerText.Text = string.Format(LangManager.T("UpdateError"), ex.Message);
            }
        }

        private async void CheckOnlineUpdate()
        {
            string repo = SettingsManager.UpdateRepo;

            _updateStatusText.Text = LangManager.T("CheckingUpdate");
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; // TLS 1.2
                string apiUrl = "https://api.github.com/repos/" + repo + "/releases/latest";
                string json = await Task.Run(delegate
                {
                    using (var wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "KDiskAnalyser/" + AppVersion.Current);
                        return wc.DownloadString(apiUrl);
                    }
                });

                var tagMatch = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([^\"]+)\"");
                if (!tagMatch.Success)
                {
                    _updateStatusText.Text = string.Format(LangManager.T("UpdateError"), "No release tag found");
                    return;
                }

                string remoteVerStr = tagMatch.Groups[1].Value.Trim();
                Version remoteVer, localVer;
                if (Version.TryParse(remoteVerStr, out remoteVer) && Version.TryParse(AppVersion.Current, out localVer) && remoteVer <= localVer)
                {
                    _updateStatusText.Text = string.Format(LangManager.T("UpToDate"), AppVersion.Current);
                    return;
                }

                var exeMatch = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+/KDiskAnalyser\\.exe)\"", RegexOptions.IgnoreCase);
                if (!exeMatch.Success)
                    exeMatch = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+\\.exe)\"", RegexOptions.IgnoreCase);
                if (!exeMatch.Success)
                {
                    _updateStatusText.Text = string.Format(LangManager.T("UpdateError"), "No .exe asset in release v" + remoteVerStr);
                    return;
                }

                string dlUrl = exeMatch.Groups[1].Value;
                _updateStatusText.Text = string.Format(LangManager.T("UpdateAvailable"), remoteVerStr);

                string tempExe = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "KDiskAnalyser_update.exe");
                await Task.Run(delegate
                {
                    using (var wc = new WebClient())
                    {
                        wc.Headers.Add("User-Agent", "KDiskAnalyser/" + AppVersion.Current);
                        wc.DownloadFile(dlUrl, tempExe);
                    }
                });

                ApplyExeUpdate(tempExe);
            }
            catch (Exception ex)
            {
                _updateStatusText.Text = string.Format(LangManager.T("UpdateError"), ex.Message);
            }
        }

        private void UpdateFromLocalFile()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = LangManager.T("UpdateFromFileBtn"),
                Filter = "KDiskAnalyser (*.exe)|*.exe",
                CheckFileExists = true
            };
            if (dlg.ShowDialog() == true)
            {
                ApplyExeUpdate(dlg.FileName);
            }
        }

        private void ApplyExeUpdate(string sourceExe)
        {
            try
            {
                string currentExe = Process.GetCurrentProcess().MainModule.FileName;
                if (string.Equals(System.IO.Path.GetFullPath(sourceExe), System.IO.Path.GetFullPath(currentExe), StringComparison.OrdinalIgnoreCase))
                    return;

                string batPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kdisk_self_update.bat");
                string script = string.Format(
                    "@echo off\r\n" +
                    "timeout /t 1 /nobreak >nul\r\n" +
                    "copy /y \"{0}\" \"{1}\" >nul\r\n" +
                    "start \"\" \"{1}\"\r\n" +
                    "del \"%~f0\"\r\n",
                    sourceExe, currentExe);

                File.WriteAllText(batPath, script, System.Text.Encoding.Default);
                Process.Start(new ProcessStartInfo
                {
                    FileName = batPath,
                    CreateNoWindow = true,
                    UseShellExecute = false
                });
                Close();
            }
            catch (Exception ex)
            {
                _updateStatusText.Text = string.Format(LangManager.T("UpdateError"), ex.Message);
            }
        }

        private void ToggleTheme()
        {
            ThemeManager.Current = ThemeManager.Current.IsDark ? ThemeManager.Light : ThemeManager.Dark;
            SettingsManager.Save();
            RebuildAllUI();
        }

        private void SetLanguage(AppLanguage lang)
        {
            if (LangManager.Current == lang) return;
            LangManager.Current = lang;
            SettingsManager.Save();
            RebuildAllUI();
        }

        private void RebuildAllUI()
        {
            BuildUI();
            PopulateDiskList();
            SwitchTab(_activeTab);
            if (_activeTab == 1) UpdateRamUI(true);
        }

        private static void AnimateViewEntrance(FrameworkElement el)
        {
            if (el == null) return;
            var tt = new TranslateTransform(0, 10);
            el.RenderTransform = tt;
            el.Opacity = 0;

            var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            var slide = new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(220))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            el.BeginAnimation(OpacityProperty, fade);
            tt.BeginAnimation(TranslateTransform.YProperty, slide);
        }

        private static void AnimateWidth(FrameworkElement el, double targetWidth, int ms)
        {
            var anim = new DoubleAnimation(0, targetWidth, TimeSpan.FromMilliseconds(ms))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            el.BeginAnimation(WidthProperty, anim);
        }

        private static Button CreateNavButton(string text, bool active, RoutedEventHandler onClick)
        {
            var btn = CreateStyledButton(text, Colors.Transparent, ThemeManager.Current.TextMuted, Colors.Transparent, new Thickness(12, 6, 12, 6), 12.5);
            btn.FontWeight = FontWeights.SemiBold;
            btn.Margin = new Thickness(3, 0, 3, 0);
            StyleNavButton(btn, active);
            btn.Click += onClick;
            return btn;
        }

        private static Button CreateStyledButton(string text, Color bg, Color fg, Color borderCol, Thickness pad, double fontSize)
        {
            var btn = new Button
            {
                Content = text,
                Background = new SolidColorBrush(bg),
                Foreground = new SolidColorBrush(fg),
                BorderBrush = new SolidColorBrush(borderCol),
                BorderThickness = new Thickness(1),
                Padding = pad,
                FontSize = fontSize,
                Cursor = Cursors.Hand
            };

            var tpl = new ControlTemplate(typeof(Button));
            var borderFactory = new FrameworkElementFactory(typeof(Border), "bd");
            borderFactory.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(BackgroundProperty));
            borderFactory.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(BorderBrushProperty));
            borderFactory.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(BorderThicknessProperty));
            borderFactory.SetValue(Border.CornerRadiusProperty, new CornerRadius(5));
            borderFactory.SetValue(Border.PaddingProperty, new TemplateBindingExtension(PaddingProperty));

            var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            contentFactory.SetValue(HorizontalAlignmentProperty, HorizontalAlignment.Center);
            contentFactory.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
            borderFactory.AppendChild(contentFactory);
            tpl.VisualTree = borderFactory;

            var disabledTrigger = new Trigger { Property = IsEnabledProperty, Value = false };
            disabledTrigger.Setters.Add(new Setter(OpacityProperty, 0.42));
            tpl.Triggers.Add(disabledTrigger);

            var hoverTrigger = new Trigger { Property = IsMouseOverProperty, Value = true };
            hoverTrigger.Setters.Add(new Setter(OpacityProperty, 0.88));
            tpl.Triggers.Add(hoverTrigger);

            btn.Template = tpl;
            return btn;
        }

        private static void StyleNavButton(Button btn, bool active)
        {
            var p = ThemeManager.Current;
            btn.Background = new SolidColorBrush(active ? Color.FromArgb(28, p.Accent.R, p.Accent.G, p.Accent.B) : Colors.Transparent);
            btn.BorderBrush = new SolidColorBrush(active ? p.Accent : Colors.Transparent);
            btn.Foreground = new SolidColorBrush(active ? p.Accent : p.TextMuted);
        }

        private static Border CreateWinBtn(string kind, bool isClose, Action onClick)
        {
            var p = ThemeManager.Current;
            var box = new Border
            {
                Width = 36,
                Height = 28,
                CornerRadius = new CornerRadius(5),
                Background = Brushes.Transparent,
                Margin = new Thickness(2, 0, 0, 0),
                Cursor = Cursors.Hand
            };

            var strokeBrush = new SolidColorBrush(p.TextMuted);
            UIElement icon;
            if (kind == "min")
            {
                icon = new Line
                {
                    X1 = 0, Y1 = 0, X2 = 10, Y2 = 0,
                    Stroke = strokeBrush,
                    StrokeThickness = 1.4,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            else if (kind == "max")
            {
                icon = new Rectangle
                {
                    Width = 9,
                    Height = 9,
                    Stroke = strokeBrush,
                    StrokeThickness = 1.3,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
            }
            else
            {
                var path = new System.Windows.Shapes.Path
                {
                    Stroke = strokeBrush,
                    StrokeThickness = 1.4,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    Data = Geometry.Parse("M 0,0 L 9,9 M 9,0 L 0,9"),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                };
                icon = path;
            }

            box.Child = icon;
            box.MouseEnter += delegate
            {
                if (isClose)
                {
                    box.Background = new SolidColorBrush(Color.FromRgb(232, 17, 35));
                    ((Shape)icon).Stroke = Brushes.White;
                }
                else
                {
                    box.Background = new SolidColorBrush(p.BgHover);
                    ((Shape)icon).Stroke = new SolidColorBrush(p.TextPrimary);
                }
            };
            box.MouseLeave += delegate
            {
                box.Background = Brushes.Transparent;
                ((Shape)icon).Stroke = new SolidColorBrush(p.TextMuted);
            };
            box.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            box.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; onClick(); };
            return box;
        }

        private static Border CreateCard()
        {
            var p = ThemeManager.Current;
            return new Border
            {
                Background = new SolidColorBrush(p.BgCard),
                BorderBrush = new SolidColorBrush(p.Border),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8)
            };
        }

        private static TextBlock AddStatRow(StackPanel parent, string label, string val, Color accent)
        {
            var p = ThemeManager.Current;
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            grid.Children.Add(new TextBlock
            {
                Text = label,
                FontSize = 12,
                Foreground = new SolidColorBrush(p.TextMuted),
                VerticalAlignment = VerticalAlignment.Center
            });
            var valTxt = new TextBlock
            {
                Text = val,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(accent),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            grid.Children.Add(valTxt);
            parent.Children.Add(grid);
            return valTxt;
        }

        private static StackPanel CreateLegendBadge(string text, Color col)
        {
            var p = ThemeManager.Current;
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 0, 0, 0) };
            sp.Children.Add(new Ellipse { Width = 7, Height = 7, Fill = new SolidColorBrush(col), Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = text, FontSize = 10.5, Foreground = new SolidColorBrush(p.TextMuted) });
            return sp;
        }

        private void ToggleMaximize()
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private static bool IsAdministrator()
        {
            try
            {
                var id = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(id);
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch { return false; }
        }
    }
}
