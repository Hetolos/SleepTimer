using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using SleepTimerApp.Services;

namespace SleepTimerApp.UI
{
    public sealed class MainWindow : Window
    {
        private static readonly int[] PresetMinutes = new int[] { 15, 30, 45, 60, 90, 120 };
        private static readonly int[] QuickBrightness = new int[] { 0, 5, 10 };

        private readonly PowerKeeper _powerKeeper = new PowerKeeper();
        private readonly AppState _state;
        private NightThemePalette _theme;
        private int _currentSystemBrightness = 50;
        private bool _isRunning;
        private bool _isBusy;
        private bool _isSystemShutdown;
        private DateTime _targetShutdownLocal;
        private TimeSpan _totalDuration;
        private CancellationTokenSource _lockCts;
        private DispatcherTimer _countdownTimer;
        private int _heartbeatCounter;

        // Visual roots & themeable elements
        private Border _rootCard;
        private Ellipse _glowOrb1;
        private Ellipse _glowOrb2;
        private Ellipse _glowOrb3;
        private System.Windows.Shapes.Path _moonPath;
        private System.Windows.Shapes.Path _starBig1;
        private System.Windows.Shapes.Path _starBig2;
        private System.Windows.Shapes.Path _constellationPath;
        private System.Windows.Shapes.Line _shootingStar;
        private readonly List<Ellipse> _starDots = new List<Ellipse>();
        private System.Windows.Shapes.Path _mountainBack;
        private System.Windows.Shapes.Path _mountainFront;
        private System.Windows.Shapes.Path _headerMoonIcon;
        private TextBlock _titleText;
        private TextBlock _subtitleText;
        private TextBlock _unitText;
        private TextBlock _countdownCaption;
        private readonly List<Button> _themeButtons = new List<Button>();

        // Pending restore banner
        private Border _restoreBanner;
        private TextBlock _restoreBannerText;
        private Button _restoreNowButton;

        // Setup view elements
        private StackPanel _setupPanel;
        private Border _timeCard;
        private Border _optionsCard;
        private TextBox _minutesInput;
        private TextBlock _etaText;
        private readonly List<Button> _presetButtons = new List<Button>();
        private TextBlock _brightnessSummaryText;
        private TextBlock _restoreHintText;
        private Slider _brightnessSlider;
        private readonly List<Button> _quickBrightButtons = new List<Button>();
        private CheckBox _preventSleepToggle;
        private CheckBox _keepDisplayCheck;
        private TextBlock _s0HintText;
        private Button _startButton;
        private TextBlock _setupFeedbackText;

        // Running view elements
        private StackPanel _runningPanel;
        private Border _countdownCard;
        private TextBlock _countdownText;
        private TextBlock _runningEtaText;
        private Border _progressTrack;
        private Border _progressFill;
        private TextBlock _lockNoticeText;
        private Border _badgePower;
        private TextBlock _badgePowerText;
        private Border _badgeBright;
        private TextBlock _badgeBrightText;
        private Border _badgeStartup;
        private TextBlock _badgeStartupText;
        private Button _stopButton;
        private Button _relockButton;

        // Themeable glass buttons/chrome
        private Button _minButton;
        private Button _closeButton;
        private Button _minusBtn;
        private Button _plusBtn;
        private Border _inputWrapper;

        public MainWindow()
        {
            _state = StateStore.Load();
            _theme = NightThemes.Get(_state.ThemeIndex);
            _currentSystemBrightness = BrightnessService.GetBrightnessOrDefault(_state.OriginalBrightness);

            ConfigureWindow();
            BuildVisualTree();
            ApplyTheme(_state.ThemeIndex, false);
            BindInitialState();

            _countdownTimer = new DispatcherTimer();
            _countdownTimer.Interval = TimeSpan.FromMilliseconds(500);
            _countdownTimer.Tick += OnCountdownTick;

            this.KeyDown += OnWindowKeyDown;
            this.Closing += OnWindowClosing;
        }

        public void NotifySystemShutdown()
        {
            _isSystemShutdown = true;
            _powerKeeper.Release();
        }

        private void ConfigureWindow()
        {
            this.Title = "SleepTimer";
            this.Width = 464;
            this.SizeToContent = SizeToContent.Height;
            this.WindowStartupLocation = WindowStartupLocation.CenterScreen;
            this.ResizeMode = ResizeMode.NoResize;
            this.AllowsTransparency = true;
            this.WindowStyle = WindowStyle.None;
            this.Background = Brushes.Transparent;
            this.Topmost = false;
            this.SnapsToDevicePixels = true;
            this.UseLayoutRounding = true;
            this.FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
        }

        private void BuildVisualTree()
        {
            Grid hostRoot = new Grid();
            hostRoot.Background = Brushes.Transparent;

            Grid outerGrid = new Grid();
            outerGrid.Margin = new Thickness(16);

            _rootCard = new Border();
            _rootCard.CornerRadius = new CornerRadius(22);
            _rootCard.BorderThickness = new Thickness(1.2);
            _rootCard.ClipToBounds = true;
            _rootCard.MinHeight = 592;
            _rootCard.Effect = new DropShadowEffect
            {
                Color = Color.FromRgb(4, 6, 16),
                BlurRadius = 24,
                ShadowDepth = 6,
                Opacity = 0.58
            };

            Grid cardGrid = new Grid();

            // Layer 0: Night sky decorative canvas (moon, aurora glow orbs, constellation, shooting star, distant hills)
            Grid decorLayer = BuildNightDecorationLayer();
            cardGrid.Children.Add(decorLayer);

            // Layer 1: Foreground content layout
            DockPanel mainDock = new DockPanel();
            mainDock.Margin = new Thickness(22, 18, 22, 26);
            mainDock.LastChildFill = true;

            // Header bar (draggable)
            Grid header = BuildHeaderBar();
            DockPanel.SetDock(header, Dock.Top);
            mainDock.Children.Add(header);

            // Optional pending brightness restore alert bar
            _restoreBanner = BuildRestoreBanner();
            DockPanel.SetDock(_restoreBanner, Dock.Top);
            mainDock.Children.Add(_restoreBanner);

            // Content host (Setup vs Running)
            Grid bodyHost = new Grid();
            bodyHost.Margin = new Thickness(0, 14, 0, 0);

            _setupPanel = BuildSetupPanel();
            _runningPanel = BuildRunningPanel();
            _runningPanel.Visibility = Visibility.Collapsed;

            bodyHost.Children.Add(_setupPanel);
            bodyHost.Children.Add(_runningPanel);
            mainDock.Children.Add(bodyHost);

            cardGrid.Children.Add(mainDock);
            cardGrid.SizeChanged += delegate
            {
                double w = cardGrid.ActualWidth;
                double h = cardGrid.ActualHeight;
                if (w > 0 && h > 0)
                {
                    cardGrid.Clip = new RectangleGeometry(new Rect(0, 0, w, h), 20.8, 20.8);
                }
            };
            _rootCard.Child = cardGrid;
            outerGrid.Children.Add(_rootCard);
            hostRoot.Children.Add(outerGrid);
            this.Content = hostRoot;

            _rootCard.MouseLeftButtonDown += OnRootMouseDown;
        }

        private Grid BuildNightDecorationLayer()
        {
            Grid layer = new Grid();
            layer.IsHitTestVisible = false;

            // Top sky canvas
            Canvas skyCanvas = new Canvas();
            skyCanvas.VerticalAlignment = VerticalAlignment.Top;
            skyCanvas.HorizontalAlignment = HorizontalAlignment.Stretch;
            skyCanvas.Height = 320;

            // Ambient aurora / moonlight glow orbs
            _glowOrb1 = new Ellipse { Width = 290, Height = 290 };
            Canvas.SetLeft(_glowOrb1, 185);
            Canvas.SetTop(_glowOrb1, -105);
            skyCanvas.Children.Add(_glowOrb1);

            _glowOrb2 = new Ellipse { Width = 260, Height = 260 };
            Canvas.SetLeft(_glowOrb2, -90);
            Canvas.SetTop(_glowOrb2, 140);
            skyCanvas.Children.Add(_glowOrb2);

            _glowOrb3 = new Ellipse { Width = 250, Height = 250 };
            Canvas.SetLeft(_glowOrb3, 210);
            Canvas.SetTop(_glowOrb3, 290);
            skyCanvas.Children.Add(_glowOrb3);

            // Delicate constellation hairlines in upper sky gap
            _constellationPath = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 176,18 L 204,34 L 222,16 L 244,30"),
                StrokeThickness = 0.75,
                Opacity = 0.28,
                StrokeDashArray = new DoubleCollection { 2, 2 }
            };
            skyCanvas.Children.Add(_constellationPath);

            // Delicate shooting star streak in upper-left/mid sky
            _shootingStar = new System.Windows.Shapes.Line
            {
                X1 = 152, Y1 = 56,
                X2 = 212, Y2 = 34,
                StrokeThickness = 1.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Opacity = 0.42
            };
            skyCanvas.Children.Add(_shootingStar);

            // Subtle decorative crescent moon tucked cleanly at mid-top sky (zero text overlap)
            _moonPath = new System.Windows.Shapes.Path();
            _moonPath.Data = Geometry.Parse("M 15,2 A 13,13 0 1 0 27,20 A 10,10 0 1 1 15,2 Z");
            _moonPath.Opacity = 0.16;
            _moonPath.RenderTransform = new ScaleTransform(1.25, 1.25);
            Canvas.SetLeft(_moonPath, 200);
            Canvas.SetTop(_moonPath, 10);
            skyCanvas.Children.Add(_moonPath);

            // Two 4-point vector starlight sparkles in open margins
            _starBig1 = new System.Windows.Shapes.Path();
            _starBig1.Data = Geometry.Parse("M 5,0 L 6.2,3.8 L 10,5 L 6.2,6.2 L 5,10 L 3.8,6.2 L 0,5 L 3.8,3.8 Z");
            _starBig1.Opacity = 0.56;
            Canvas.SetLeft(_starBig1, 236);
            Canvas.SetTop(_starBig1, 14);
            skyCanvas.Children.Add(_starBig1);

            _starBig2 = new System.Windows.Shapes.Path();
            _starBig2.Data = Geometry.Parse("M 3.5,0 L 4.4,2.6 L 7,3.5 L 4.4,4.4 L 3.5,7 L 2.6,4.4 L 0,3.5 L 2.6,2.6 Z");
            _starBig2.Opacity = 0.45;
            Canvas.SetLeft(_starBig2, 166);
            Canvas.SetTop(_starBig2, 26);
            skyCanvas.Children.Add(_starBig2);

            // Scatter starfield dots across upper & side sky margins
            double[,] stars = new double[,]
            {
                { 175, 17, 2.2, 0.52 },
                { 203, 33, 2.0, 0.48 },
                { 221, 15, 2.4, 0.55 },
                { 243, 29, 1.8, 0.45 },
                { 16, 86, 1.8, 0.36 },
                { 412, 74, 2.0, 0.44 },
                { 416, 152, 1.6, 0.30 },
                { 14, 240, 1.8, 0.32 },
                { 414, 286, 1.8, 0.34 },
                { 324, 58, 1.6, 0.38 },
                { 140, 14, 1.5, 0.32 }
            };

            for (int i = 0; i < stars.GetLength(0); i++)
            {
                Ellipse dot = new Ellipse
                {
                    Width = stars[i, 2],
                    Height = stars[i, 2],
                    Opacity = stars[i, 3]
                };
                Canvas.SetLeft(dot, stars[i, 0]);
                Canvas.SetTop(dot, stars[i, 1]);
                _starDots.Add(dot);
                skyCanvas.Children.Add(dot);
            }
            layer.Children.Add(skyCanvas);

            // Distant layered night mountain silhouettes anchored to the bottom of the card (works at any height)
            Canvas bottomHills = new Canvas();
            bottomHills.VerticalAlignment = VerticalAlignment.Bottom;
            bottomHills.HorizontalAlignment = HorizontalAlignment.Stretch;
            bottomHills.Height = 120;

            _mountainBack = new System.Windows.Shapes.Path();
            _mountainBack.Data = Geometry.Parse("M 0,120 L 0,58 Q 74,14 156,48 Q 242,84 326,30 Q 382,0 434,42 L 434,120 Z");
            _mountainBack.Opacity = 0.55;
            bottomHills.Children.Add(_mountainBack);

            _mountainFront = new System.Windows.Shapes.Path();
            _mountainFront.Data = Geometry.Parse("M 0,120 L 0,80 Q 94,46 188,78 Q 278,104 362,60 Q 400,42 434,68 L 434,120 Z");
            _mountainFront.Opacity = 0.80;
            bottomHills.Children.Add(_mountainFront);

            layer.Children.Add(bottomHills);
            return layer;
        }

        private Grid BuildHeaderBar()
        {
            Grid header = new Grid();
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            // Left: Brand icon + title
            StackPanel brandStack = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            Border iconBadge = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(10),
                Background = NightThemePalette.Brush("#26FFFFFF"),
                BorderBrush = NightThemePalette.Brush("#38FFFFFF"),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 10, 0)
            };

            _headerMoonIcon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 11,1.5 A 9.5,9.5 0 1 0 20,14.5 A 7.3,7.3 0 1 1 11,1.5 Z"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Width = 19,
                Height = 19,
                Stretch = Stretch.Uniform
            };
            iconBadge.Child = _headerMoonIcon;
            brandStack.Children.Add(iconBadge);

            StackPanel titleCol = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            _titleText = new TextBlock
            {
                Text = "SleepTimer",
                FontSize = 16.5,
                FontWeight = FontWeights.SemiBold
            };
            _subtitleText = new TextBlock
            {
                Text = "夜航定时关机与唤醒守护",
                FontSize = 11,
                Margin = new Thickness(0, 1, 0, 0)
            };
            titleCol.Children.Add(_titleText);
            titleCol.Children.Add(_subtitleText);
            brandStack.Children.Add(titleCol);

            Grid.SetColumn(brandStack, 0);
            header.Children.Add(brandStack);

            // Right: Theme palette dots + window chrome buttons
            StackPanel rightControls = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };

            Border swatchHost = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = NightThemePalette.Brush("#24000000"),
                BorderBrush = NightThemePalette.Brush("#24FFFFFF"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(6, 4, 6, 4),
                Margin = new Thickness(0, 0, 10, 0)
            };
            StackPanel swatchRow = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < NightThemes.All.Length; i++)
            {
                int idx = i;
                NightThemePalette pal = NightThemes.All[i];
                Button dotBtn = CreateThemeSwatchButton(pal, idx);
                _themeButtons.Add(dotBtn);
                swatchRow.Children.Add(dotBtn);
            }
            swatchHost.Child = swatchRow;
            rightControls.Children.Add(swatchHost);

            _minButton = CreateChromeIconButton("M 2,8 L 12,8", "最小化");
            _minButton.Click += delegate { this.WindowState = WindowState.Minimized; };
            _minButton.Margin = new Thickness(0, 0, 4, 0);
            rightControls.Children.Add(_minButton);

            _closeButton = CreateChromeIconButton("M 2,2 L 12,12 M 12,2 L 2,12", "关闭");
            _closeButton.Click += OnCloseButtonClick;
            rightControls.Children.Add(_closeButton);

            Grid.SetColumn(rightControls, 1);
            header.Children.Add(rightControls);

            return header;
        }

        private Button CreateThemeSwatchButton(NightThemePalette pal, int index)
        {
            Button btn = new Button
            {
                Width = 18,
                Height = 18,
                Margin = new Thickness(2.5, 0, 2.5, 0),
                Cursor = Cursors.Hand,
                ToolTip = pal.Name,
                Tag = index,
                Background = NightThemePalette.Brush(pal.SwatchHex),
                BorderBrush = Brushes.Transparent,
                BorderThickness = new Thickness(1.8)
            };

            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory outer = new FrameworkElementFactory(typeof(Border));
            outer.SetValue(Border.CornerRadiusProperty, new CornerRadius(9));
            outer.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            outer.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            outer.SetValue(Border.PaddingProperty, new Thickness(2));

            FrameworkElementFactory inner = new FrameworkElementFactory(typeof(Ellipse));
            inner.SetBinding(Shape.FillProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            outer.AppendChild(inner);
            tpl.VisualTree = outer;
            btn.Template = tpl;

            btn.Click += delegate { ApplyTheme(index, true); };
            return btn;
        }

        private Button CreateChromeIconButton(string pathData, string tooltip)
        {
            Button btn = new Button
            {
                Width = 28,
                Height = 28,
                Cursor = Cursors.Hand,
                ToolTip = tooltip,
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0)
            };

            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(pathData),
                Stroke = NightThemePalette.Brush("#C8D4F0"),
                StrokeThickness = 1.6,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                Width = 11,
                Height = 11,
                Stretch = Stretch.Uniform
            };
            btn.Content = icon;
            btn.Template = BuildRoundedButtonTemplate(8, "#26FFFFFF", "#3AFFFFFF");
            return btn;
        }

        private Border BuildRestoreBanner()
        {
            Border banner = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 8, 10, 8),
                Margin = new Thickness(0, 10, 0, 0),
                Visibility = Visibility.Collapsed
            };

            Grid g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _restoreBannerText = new TextBlock
            {
                FontSize = 12,
                VerticalAlignment = VerticalAlignment.Center,
                TextWrapping = TextWrapping.Wrap
            };
            Grid.SetColumn(_restoreBannerText, 0);
            g.Children.Add(_restoreBannerText);

            _restoreNowButton = new Button
            {
                Content = "立即恢复",
                FontSize = 11.5,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(8, 0, 0, 0),
                Cursor = Cursors.Hand,
                Foreground = Brushes.White
            };
            _restoreNowButton.Template = BuildRoundedButtonTemplate(8, "#38FFFFFF", "#50FFFFFF");
            _restoreNowButton.Click += OnRestorePendingBrightnessClick;
            Grid.SetColumn(_restoreNowButton, 1);
            g.Children.Add(_restoreNowButton);

            banner.Child = g;
            return banner;
        }

        private StackPanel BuildSetupPanel()
        {
            StackPanel panel = new StackPanel();

            // Card 1: Shutdown duration & presets
            _timeCard = CreateGlassCard(new Thickness(16, 14, 16, 15));
            StackPanel timeStack = new StackPanel();

            Grid timeHeader = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            timeHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            timeHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel timeTitleRow = CreateSectionTitle("M 7,1 A 6,6 0 1 0 7,13 A 6,6 0 1 0 7,1 Z M 7,3.5 L 7,7 L 9.5,8.6", "自动关机定时");
            Grid.SetColumn(timeTitleRow, 0);
            timeHeader.Children.Add(timeTitleRow);

            _etaText = new TextBlock
            {
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_etaText, 1);
            timeHeader.Children.Add(_etaText);
            timeStack.Children.Add(timeHeader);

            // Stepper + Big numeric input
            Grid inputRow = new Grid { Margin = new Thickness(0, 0, 0, 12) };
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _minusBtn = CreateStepperButton("-5");
            _minusBtn.Click += delegate { AdjustMinutes(-5); };
            Grid.SetColumn(_minusBtn, 0);
            inputRow.Children.Add(_minusBtn);

            _inputWrapper = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1.2),
                Margin = new Thickness(10, 0, 10, 0),
                Height = 48
            };
            Grid innerInputGrid = new Grid();
            innerInputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            innerInputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _minutesInput = new TextBox
            {
                FontSize = 24,
                FontWeight = FontWeights.SemiBold,
                FontFamily = new FontFamily("Consolas, Segoe UI"),
                Background = Brushes.Transparent,
                BorderThickness = new Thickness(0),
                TextAlignment = TextAlignment.Center,
                VerticalContentAlignment = VerticalAlignment.Center,
                CaretBrush = Brushes.White,
                MaxLength = 4,
                Padding = new Thickness(24, 0, 0, 0)
            };
            _minutesInput.TextChanged += OnMinutesTextChanged;
            _minutesInput.PreviewTextInput += OnNumericPreviewTextInput;
            Grid.SetColumn(_minutesInput, 0);
            innerInputGrid.Children.Add(_minutesInput);

            _unitText = new TextBlock
            {
                Text = "分钟",
                FontSize = 12.5,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 2, 14, 0)
            };
            Grid.SetColumn(_unitText, 1);
            innerInputGrid.Children.Add(_unitText);

            _inputWrapper.Child = innerInputGrid;
            Grid.SetColumn(_inputWrapper, 1);
            inputRow.Children.Add(_inputWrapper);

            _plusBtn = CreateStepperButton("+5");
            _plusBtn.Click += delegate { AdjustMinutes(5); };
            Grid.SetColumn(_plusBtn, 2);
            inputRow.Children.Add(_plusBtn);

            timeStack.Children.Add(inputRow);

            // 6 Quick duration capsules (2 rows x 3 cols)
            UniformGrid presetGrid = new UniformGrid { Rows = 2, Columns = 3 };
            for (int i = 0; i < PresetMinutes.Length; i++)
            {
                int mins = PresetMinutes[i];
                Button pill = new Button
                {
                    Content = mins + " 分钟",
                    Tag = mins,
                    Height = 31,
                    Margin = new Thickness(3.5),
                    FontSize = 12.5,
                    FontWeight = FontWeights.Medium,
                    Cursor = Cursors.Hand,
                    BorderThickness = new Thickness(1)
                };
                pill.Template = BuildPillButtonTemplate(9);
                pill.Click += delegate
                {
                    _minutesInput.Text = mins.ToString(CultureInfo.InvariantCulture);
                    UpdatePresetHighlight();
                };
                _presetButtons.Add(pill);
                presetGrid.Children.Add(pill);
            }
            timeStack.Children.Add(presetGrid);

            _timeCard.Child = timeStack;
            panel.Children.Add(_timeCard);

            // Card 2: Brightness & Anti-Sleep protection
            _optionsCard = CreateGlassCard(new Thickness(16, 13, 16, 14));
            _optionsCard.Margin = new Thickness(0, 12, 0, 0);
            StackPanel optStack = new StackPanel();

            // Brightness header
            Grid brightHeader = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            brightHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            brightHeader.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel brightTitle = CreateSectionTitle("M 7,3.5 A 3.5,3.5 0 1 0 7,10.5 A 3.5,3.5 0 1 0 7,3.5 Z M 7,0.5 L 7,2 M 7,12 L 7,13.5 M 0.5,7 L 2,7 M 12,7 L 13.5,7 M 2.4,2.4 L 3.5,3.5 M 10.5,10.5 L 11.6,11.6 M 11.6,2.4 L 10.5,3.5 M 3.5,10.5 L 2.4,11.6", "夜间锁屏亮度");
            Grid.SetColumn(brightTitle, 0);
            brightHeader.Children.Add(brightTitle);

            _brightnessSummaryText = new TextBlock
            {
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(_brightnessSummaryText, 1);
            brightHeader.Children.Add(_brightnessSummaryText);
            optStack.Children.Add(brightHeader);

            // Slider + Quick brightness presets
            Grid sliderRow = new Grid { Margin = new Thickness(0, 2, 0, 4) };
            sliderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sliderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            _brightnessSlider = new Slider
            {
                Minimum = 0,
                Maximum = 50,
                TickFrequency = 1,
                IsSnapToTickEnabled = true,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0),
                Cursor = Cursors.Hand
            };
            _brightnessSlider.Template = BuildSleekSliderTemplate();
            _brightnessSlider.ValueChanged += OnBrightnessSliderChanged;
            Grid.SetColumn(_brightnessSlider, 0);
            sliderRow.Children.Add(_brightnessSlider);

            StackPanel qBrightRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            for (int i = 0; i < QuickBrightness.Length; i++)
            {
                int lv = QuickBrightness[i];
                Button qb = new Button
                {
                    Content = lv + "%",
                    Tag = lv,
                    Width = 34,
                    Height = 23,
                    Margin = new Thickness(3, 0, 0, 0),
                    FontSize = 11,
                    Cursor = Cursors.Hand,
                    BorderThickness = new Thickness(1)
                };
                qb.Template = BuildPillButtonTemplate(7);
                qb.Click += delegate { _brightnessSlider.Value = lv; };
                _quickBrightButtons.Add(qb);
                qBrightRow.Children.Add(qb);
            }
            Grid.SetColumn(qBrightRow, 1);
            sliderRow.Children.Add(qBrightRow);
            optStack.Children.Add(sliderRow);

            _restoreHintText = new TextBlock
            {
                FontSize = 11,
                Margin = new Thickness(0, 2, 0, 10)
            };
            optStack.Children.Add(_restoreHintText);

            // Subtle divider
            Border divider = new Border
            {
                Height = 1,
                Background = NightThemePalette.Brush("#1EFFFFFF"),
                Margin = new Thickness(0, 0, 0, 10)
            };
            optStack.Children.Add(divider);

            // Anti-Sleep main switch
            Grid sleepRow = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            sleepRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            sleepRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            StackPanel sleepTitle = CreateSectionTitle("M 7,1 L 12.5,3.2 L 12.5,7.4 C 12.5,10.5 10.1,12.7 7,13.8 C 3.9,12.7 1.5,10.5 1.5,7.4 L 1.5,3.2 Z", "倒计时期间阻止休眠 / 待机");
            Grid.SetColumn(sleepTitle, 0);
            sleepRow.Children.Add(sleepTitle);

            _preventSleepToggle = new CheckBox
            {
                IsChecked = true,
                Cursor = Cursors.Hand,
                VerticalAlignment = VerticalAlignment.Center
            };
            _preventSleepToggle.Template = BuildToggleSwitchTemplate();
            _preventSleepToggle.Checked += OnPowerOptionChanged;
            _preventSleepToggle.Unchecked += OnPowerOptionChanged;
            Grid.SetColumn(_preventSleepToggle, 1);
            sleepRow.Children.Add(_preventSleepToggle);
            optStack.Children.Add(sleepRow);

            // S0 Strong keep-display option
            _keepDisplayCheck = new CheckBox
            {
                IsChecked = true,
                Cursor = Cursors.Hand,
                Content = "强防 S0 待机（保持极低亮不息屏，推荐现代待机机型）",
                FontSize = 11.8,
                Margin = new Thickness(2, 0, 0, 4)
            };
            _keepDisplayCheck.Template = BuildCompactCheckTemplate();
            _keepDisplayCheck.Checked += OnPowerOptionChanged;
            _keepDisplayCheck.Unchecked += OnPowerOptionChanged;
            optStack.Children.Add(_keepDisplayCheck);

            _s0HintText = new TextBlock
            {
                FontSize = 10.8,
                Margin = new Thickness(22, 0, 0, 0),
                TextWrapping = TextWrapping.Wrap
            };
            optStack.Children.Add(_s0HintText);

            _optionsCard.Child = optStack;
            panel.Children.Add(_optionsCard);

            // Primary launch button
            _startButton = new Button
            {
                Content = "启动定时并锁屏",
                Height = 46,
                Margin = new Thickness(0, 14, 0, 0),
                FontSize = 15,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(0)
            };
            _startButton.Template = BuildPrimaryGradientButtonTemplate(13);
            _startButton.Click += OnStartButtonClick;
            panel.Children.Add(_startButton);

            _setupFeedbackText = new TextBlock
            {
                FontSize = 11.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 8, 0, 0),
                MinHeight = 16
            };
            panel.Children.Add(_setupFeedbackText);

            return panel;
        }

        private StackPanel BuildRunningPanel()
        {
            StackPanel panel = new StackPanel();

            // Main countdown card
            _countdownCard = CreateGlassCard(new Thickness(18, 22, 18, 20));
            StackPanel cdStack = new StackPanel();

            _countdownCaption = new TextBlock
            {
                Text = "距离自动关机剩余",
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            cdStack.Children.Add(_countdownCaption);

            _countdownText = new TextBlock
            {
                Text = "00:30:00",
                FontSize = 48,
                FontWeight = FontWeights.Bold,
                FontFamily = new FontFamily("Consolas, Segoe UI"),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 6, 0, 4)
            };
            cdStack.Children.Add(_countdownText);

            _runningEtaText = new TextBlock
            {
                Text = "预计 00:00 自动关机",
                FontSize = 12.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 16)
            };
            cdStack.Children.Add(_runningEtaText);

            // Progress bar
            _progressTrack = new Border
            {
                Height = 7,
                CornerRadius = new CornerRadius(3.5),
                Background = NightThemePalette.Brush("#26FFFFFF"),
                ClipToBounds = true
            };
            _progressFill = new Border
            {
                Height = 7,
                CornerRadius = new CornerRadius(3.5),
                HorizontalAlignment = HorizontalAlignment.Left,
                Width = 0
            };
            _progressTrack.Child = _progressFill;
            cdStack.Children.Add(_progressTrack);

            _lockNoticeText = new TextBlock
            {
                Text = "已启动守护，3 秒后自动锁屏...",
                FontSize = 12,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 14, 0, 0)
            };
            cdStack.Children.Add(_lockNoticeText);

            _countdownCard.Child = cdStack;
            panel.Children.Add(_countdownCard);

            // 3 Active Protection Status Badges
            StackPanel badgeList = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };

            _badgePower = CreateStatusBadge("M 7,1 L 12.5,3.2 L 12.5,7.4 C 12.5,10.5 10.1,12.7 7,13.8 C 3.9,12.7 1.5,10.5 1.5,7.4 L 1.5,3.2 Z", out _badgePowerText);
            badgeList.Children.Add(_badgePower);

            _badgeBright = CreateStatusBadge("M 7,3.5 A 3.5,3.5 0 1 0 7,10.5 A 3.5,3.5 0 1 0 7,3.5 Z M 7,0.5 L 7,2 M 7,12 L 7,13.5 M 0.5,7 L 2,7 M 12,7 L 13.5,7", out _badgeBrightText);
            _badgeBright.Margin = new Thickness(0, 8, 0, 0);
            badgeList.Children.Add(_badgeBright);

            _badgeStartup = CreateStatusBadge("M 2,7.5 L 5.5,11 L 12,3.5", out _badgeStartupText);
            _badgeStartup.Margin = new Thickness(0, 8, 0, 0);
            badgeList.Children.Add(_badgeStartup);

            panel.Children.Add(badgeList);

            // Action row: Cancel & Restore + Re-lock now
            Grid actionRow = new Grid { Margin = new Thickness(0, 16, 0, 0) };
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.65, GridUnitType.Star) });
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(10) });
            actionRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            _stopButton = new Button
            {
                Content = "取消定时并恢复",
                Height = 46,
                FontSize = 14.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = Brushes.White,
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(0)
            };
            _stopButton.Template = BuildPrimaryGradientButtonTemplate(13);
            _stopButton.Click += OnStopButtonClick;
            Grid.SetColumn(_stopButton, 0);
            actionRow.Children.Add(_stopButton);

            _relockButton = new Button
            {
                Content = "立即锁屏",
                Height = 46,
                FontSize = 13.5,
                FontWeight = FontWeights.Medium,
                Foreground = Brushes.White,
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(1)
            };
            _relockButton.Template = BuildPillButtonTemplate(13);
            _relockButton.Click += delegate { SystemActions.LockScreenNow(); };
            Grid.SetColumn(_relockButton, 2);
            actionRow.Children.Add(_relockButton);

            panel.Children.Add(actionRow);

            return panel;
        }

        private Border CreateGlassCard(Thickness padding)
        {
            return new Border
            {
                CornerRadius = new CornerRadius(16),
                BorderThickness = new Thickness(1),
                Padding = padding
            };
        }

        private StackPanel CreateSectionTitle(string iconPathData, string text)
        {
            StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Shapes.Path p = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(iconPathData),
                Stroke = NightThemePalette.Brush("#C4D2F5"),
                StrokeThickness = 1.4,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 14,
                Height = 14,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(0, 0, 7, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            TextBlock tb = new TextBlock
            {
                Text = text,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = NightThemePalette.Brush("#EAEFFF"),
                VerticalAlignment = VerticalAlignment.Center
            };
            sp.Children.Add(p);
            sp.Children.Add(tb);
            return sp;
        }

        private Button CreateStepperButton(string label)
        {
            Button btn = new Button
            {
                Content = label,
                Width = 44,
                Height = 48,
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Cursor = Cursors.Hand,
                BorderThickness = new Thickness(1)
            };
            btn.Template = BuildPillButtonTemplate(12);
            return btn;
        }

        private Border CreateStatusBadge(string iconData, out TextBlock label)
        {
            Border b = new Border
            {
                CornerRadius = new CornerRadius(11),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 9, 12, 9)
            };

            StackPanel row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Shapes.Path icon = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(iconData),
                Stroke = Brushes.White,
                StrokeThickness = 1.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 14,
                Height = 14,
                Stretch = Stretch.Uniform,
                Margin = new Thickness(0, 0, 9, 0),
                Tag = "BadgeIcon"
            };
            label = new TextBlock
            {
                FontSize = 12.2,
                FontWeight = FontWeights.Medium,
                VerticalAlignment = VerticalAlignment.Center
            };
            row.Children.Add(icon);
            row.Children.Add(label);
            b.Child = row;
            return b;
        }

        private void ApplyTheme(int index, bool persist)
        {
            int safeIdx = BrightnessService.Clamp(index, 0, NightThemes.All.Length - 1);
            _state.ThemeIndex = safeIdx;
            _theme = NightThemes.Get(safeIdx);

            // Root background & border
            _rootCard.Background = NightThemePalette.Linear3(_theme.BgTopHex, _theme.BgMidHex, _theme.BgBottomHex);
            _rootCard.BorderBrush = NightThemePalette.Brush(_theme.WindowBorderHex);

            // Night sky decor
            _glowOrb1.Fill = NightThemePalette.GlowOrb(_theme.GlowPrimaryHex, 58);
            _glowOrb2.Fill = NightThemePalette.GlowOrb(_theme.GlowSecondaryHex, 44);
            _glowOrb3.Fill = NightThemePalette.GlowOrb(_theme.GlowTertiaryHex, 36);
            _moonPath.Fill = NightThemePalette.Brush(_theme.MoonFillHex);
            _starBig1.Fill = NightThemePalette.Brush(_theme.MoonFillHex);
            _starBig2.Fill = NightThemePalette.Brush(_theme.StarTintHex);
            _constellationPath.Stroke = NightThemePalette.Brush(_theme.StarTintHex);
            LinearGradientBrush meteorBrush = new LinearGradientBrush(
                Color.FromArgb(0, 255, 255, 255),
                NightThemePalette.ParseColor(_theme.MoonFillHex),
                new Point(0, 1),
                new Point(1, 0));
            meteorBrush.Freeze();
            _shootingStar.Stroke = meteorBrush;
            Brush starBrush = NightThemePalette.Brush(_theme.StarTintHex);
            for (int i = 0; i < _starDots.Count; i++) _starDots[i].Fill = starBrush;
            _mountainBack.Fill = NightThemePalette.Brush(_theme.MountainBackHex);
            _mountainFront.Fill = NightThemePalette.Brush(_theme.MountainFrontHex);
            _headerMoonIcon.Fill = NightThemePalette.Brush(_theme.MoonFillHex);

            // Typography
            _titleText.Foreground = NightThemePalette.Brush(_theme.TextPrimaryHex);
            _subtitleText.Foreground = NightThemePalette.Brush(_theme.TextSecondaryHex);
            _unitText.Foreground = NightThemePalette.Brush(_theme.TextMutedHex);
            _countdownCaption.Foreground = NightThemePalette.Brush(_theme.TextSecondaryHex);
            _etaText.Foreground = NightThemePalette.Brush(_theme.AccentTextHex);
            _minutesInput.Foreground = NightThemePalette.Brush(_theme.TextPrimaryHex);
            _brightnessSummaryText.Foreground = NightThemePalette.Brush(_theme.WarmAmberHex);
            _restoreHintText.Foreground = NightThemePalette.Brush(_theme.MintSuccessHex);
            _keepDisplayCheck.Foreground = NightThemePalette.Brush(_theme.TextSecondaryHex);
            _s0HintText.Foreground = NightThemePalette.Brush(_theme.TextMutedHex);
            _countdownText.Foreground = NightThemePalette.Brush(_theme.TextPrimaryHex);
            _runningEtaText.Foreground = NightThemePalette.Brush(_theme.AccentTextHex);
            _lockNoticeText.Foreground = NightThemePalette.Brush(_theme.WarmAmberHex);

            // Cards & input
            Brush cardBg = NightThemePalette.Brush(_theme.CardBgHex);
            Brush cardBorder = NightThemePalette.Brush(_theme.CardBorderHex);
            _timeCard.Background = cardBg;
            _timeCard.BorderBrush = cardBorder;
            _optionsCard.Background = cardBg;
            _optionsCard.BorderBrush = cardBorder;
            _countdownCard.Background = cardBg;
            _countdownCard.BorderBrush = cardBorder;
            _inputWrapper.Background = NightThemePalette.Brush(_theme.InputBgHex);
            _inputWrapper.BorderBrush = NightThemePalette.Brush(_theme.InputBorderHex);

            // Restore banner
            _restoreBanner.Background = NightThemePalette.Brush(_theme.WarmAmberSoftHex);
            _restoreBanner.BorderBrush = NightThemePalette.Brush(_theme.WarmAmberHex);
            _restoreBannerText.Foreground = NightThemePalette.Brush(_theme.TextPrimaryHex);
            _restoreNowButton.Background = NightThemePalette.Brush(_theme.WarmAmberHex);

            // Steppers & Re-lock
            Brush stepperBg = NightThemePalette.Brush(_theme.InputBgHex);
            Brush stepperBorder = NightThemePalette.Brush(_theme.CardBorderHex);
            Brush textPrimary = NightThemePalette.Brush(_theme.TextPrimaryHex);
            _minusBtn.Background = stepperBg;
            _minusBtn.BorderBrush = stepperBorder;
            _minusBtn.Foreground = textPrimary;
            _plusBtn.Background = stepperBg;
            _plusBtn.BorderBrush = stepperBorder;
            _plusBtn.Foreground = textPrimary;
            _relockButton.Background = NightThemePalette.Brush(_theme.CardBgHex);
            _relockButton.BorderBrush = NightThemePalette.Brush(_theme.AccentPillBorderHex);
            _relockButton.Foreground = textPrimary;

            // Primary & Stop buttons + Progress fill
            _startButton.Background = NightThemePalette.Linear(_theme.PrimaryStartHex, _theme.PrimaryEndHex, new Point(0, 0.5), new Point(1, 0.5));
            _stopButton.Background = NightThemePalette.Linear(_theme.DangerStartHex, _theme.DangerEndHex, new Point(0, 0.5), new Point(1, 0.5));
            _progressFill.Background = NightThemePalette.Linear(_theme.PrimaryStartHex, _theme.MintSuccessHex, new Point(0, 0.5), new Point(1, 0.5));

            // Status badges
            ApplyBadgeColors(_badgePower, _badgePowerText, _theme.GuardSoftBgHex, _theme.GuardBadgeHex);
            ApplyBadgeColors(_badgeBright, _badgeBrightText, _theme.WarmAmberSoftHex, _theme.WarmAmberHex);
            ApplyBadgeColors(_badgeStartup, _badgeStartupText, _theme.MintSoftBgHex, _theme.MintSuccessHex);

            // Slider & Toggle accent colors
            _brightnessSlider.Foreground = NightThemePalette.Brush(_theme.WarmAmberHex);
            _preventSleepToggle.Foreground = NightThemePalette.Brush(_theme.MintSuccessHex);
            _keepDisplayCheck.BorderBrush = NightThemePalette.Brush(_theme.GuardBadgeHex);

            // Theme dot selection ring
            for (int i = 0; i < _themeButtons.Count; i++)
            {
                _themeButtons[i].BorderBrush = (i == safeIdx) ? Brushes.White : Brushes.Transparent;
            }

            UpdatePresetHighlight();
            UpdateQuickBrightnessHighlight();

            if (persist)
            {
                StateStore.Save(_state);
            }
        }

        private void ApplyBadgeColors(Border badge, TextBlock text, string bgHex, string accentHex)
        {
            badge.Background = NightThemePalette.Brush(bgHex);
            badge.BorderBrush = NightThemePalette.Brush(accentHex);
            text.Foreground = NightThemePalette.Brush(_theme.TextPrimaryHex);
            StackPanel sp = badge.Child as StackPanel;
            if (sp != null && sp.Children.Count > 0)
            {
                System.Windows.Shapes.Path icon = sp.Children[0] as System.Windows.Shapes.Path;
                if (icon != null)
                {
                    icon.Stroke = NightThemePalette.Brush(accentHex);
                }
            }
        }

        private void BindInitialState()
        {
            _minutesInput.Text = _state.LastMinutes.ToString(CultureInfo.InvariantCulture);
            _brightnessSlider.Value = _state.DimBrightness;
            _preventSleepToggle.IsChecked = _state.PreventSleep;
            _keepDisplayCheck.IsChecked = _state.KeepDisplayOn;

            UpdateEtaLabel();
            UpdateBrightnessLabels();
            UpdatePowerOptionUI();
            UpdateRestoreBannerVisibility();
            UpdatePresetHighlight();
            UpdateQuickBrightnessHighlight();
        }

        private void UpdateRestoreBannerVisibility()
        {
            if (_state.PendingRestore && !_isRunning)
            {
                _restoreBannerText.Text = string.Format(
                    CultureInfo.InvariantCulture,
                    "检测到上次定时前的原亮度为 {0}%（当前 {1}%）",
                    _state.OriginalBrightness,
                    _currentSystemBrightness);
                _restoreBanner.Visibility = Visibility.Visible;
            }
            else
            {
                _restoreBanner.Visibility = Visibility.Collapsed;
            }
        }

        private void UpdateEtaLabel()
        {
            int mins;
            if (int.TryParse(_minutesInput.Text, out mins) && mins >= 1 && mins <= 1440)
            {
                DateTime eta = DateTime.Now.AddMinutes(mins);
                string prefix = (eta.Date > DateTime.Today) ? "次日 " : "";
                _etaText.Text = string.Format(CultureInfo.InvariantCulture, "预计 {0}{1:HH:mm} 关机", prefix, eta);
            }
            else
            {
                _etaText.Text = "请输入 1 ~ 1440 分钟";
            }
        }

        private void UpdateBrightnessLabels()
        {
            int targetDim = (int)Math.Round(_brightnessSlider.Value);
            int restoreTarget = _state.PendingRestore ? _state.OriginalBrightness : _currentSystemBrightness;
            _brightnessSummaryText.Text = string.Format(CultureInfo.InvariantCulture, "当前 {0}%  \u2192  {1}%", _currentSystemBrightness, targetDim);
            _restoreHintText.Text = string.Format(CultureInfo.InvariantCulture, "已启用：下次开机或取消定时后自动恢复至 {0}%（用完自动卸载自启）", restoreTarget);
            UpdateQuickBrightnessHighlight();
        }

        private void UpdatePowerOptionUI()
        {
            bool prevent = _preventSleepToggle.IsChecked == true;
            _keepDisplayCheck.IsEnabled = prevent;
            _keepDisplayCheck.Opacity = prevent ? 1.0 : 0.45;
            bool keepDisplay = _keepDisplayCheck.IsChecked == true;

            if (!prevent)
            {
                _s0HintText.Text = "已关闭防休眠：系统将按 Windows 默认电源策略休眠或待机。";
            }
            else if (keepDisplay)
            {
                _s0HintText.Text = "纯进程级双层电源请求，不改系统电源方案；锁屏期间压暗屏幕并阻止进 S0 待机。";
            }
            else
            {
                _s0HintText.Text = "允许锁屏后正常黑屏并维持后台执行（注：S0 机型在电池供电时 5 分钟后可能仍被系统挂起）。";
            }
        }

        private void UpdatePresetHighlight()
        {
            int currentMins;
            bool valid = int.TryParse(_minutesInput.Text, out currentMins);
            for (int i = 0; i < _presetButtons.Count; i++)
            {
                Button b = _presetButtons[i];
                int val = (int)b.Tag;
                bool active = valid && val == currentMins;
                b.Background = active ? NightThemePalette.Brush(_theme.AccentPillBgHex) : NightThemePalette.Brush(_theme.InputBgHex);
                b.BorderBrush = active ? NightThemePalette.Brush(_theme.AccentPillBorderHex) : NightThemePalette.Brush("#24FFFFFF");
                b.Foreground = active ? NightThemePalette.Brush(_theme.TextPrimaryHex) : NightThemePalette.Brush(_theme.TextSecondaryHex);
            }
        }

        private void UpdateQuickBrightnessHighlight()
        {
            int currentDim = (int)Math.Round(_brightnessSlider.Value);
            for (int i = 0; i < _quickBrightButtons.Count; i++)
            {
                Button b = _quickBrightButtons[i];
                int val = (int)b.Tag;
                bool active = (val == currentDim);
                b.Background = active ? NightThemePalette.Brush(_theme.WarmAmberSoftHex) : NightThemePalette.Brush(_theme.InputBgHex);
                b.BorderBrush = active ? NightThemePalette.Brush(_theme.WarmAmberHex) : NightThemePalette.Brush("#24FFFFFF");
                b.Foreground = active ? NightThemePalette.Brush(_theme.WarmAmberHex) : NightThemePalette.Brush(_theme.TextSecondaryHex);
            }
        }

        private void AdjustMinutes(int delta)
        {
            int current;
            if (!int.TryParse(_minutesInput.Text, out current))
            {
                current = 30;
            }
            int next = BrightnessService.Clamp(current + delta, 1, 1440);
            _minutesInput.Text = next.ToString(CultureInfo.InvariantCulture);
            UpdatePresetHighlight();
        }

        private void OnMinutesTextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateEtaLabel();
            UpdatePresetHighlight();
            _setupFeedbackText.Text = "";
        }

        private void OnNumericPreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            for (int i = 0; i < e.Text.Length; i++)
            {
                if (!char.IsDigit(e.Text[i]))
                {
                    e.Handled = true;
                    return;
                }
            }
        }

        private void OnBrightnessSliderChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_brightnessSummaryText == null) return;
            UpdateBrightnessLabels();
        }

        private void OnPowerOptionChanged(object sender, RoutedEventArgs e)
        {
            if (_s0HintText == null) return;
            UpdatePowerOptionUI();
        }

        private void OnRestorePendingBrightnessClick(object sender, RoutedEventArgs e)
        {
            if (_isBusy) return;
            int target = _state.OriginalBrightness;
            _restoreNowButton.IsEnabled = false;
            Task.Run(delegate
            {
                bool ok = BrightnessService.SetBrightness(target);
                StartupManager.DisableRestoreOnStartup();
                _state.PendingRestore = false;
                StateStore.Save(_state);
                int refreshed = BrightnessService.GetBrightnessOrDefault(target);
                Dispatcher.Invoke(delegate
                {
                    _currentSystemBrightness = refreshed;
                    _restoreNowButton.IsEnabled = true;
                    UpdateRestoreBannerVisibility();
                    UpdateBrightnessLabels();
                    _setupFeedbackText.Foreground = NightThemePalette.Brush(ok ? _theme.MintSuccessHex : _theme.WarmAmberHex);
                    _setupFeedbackText.Text = ok
                        ? string.Format(CultureInfo.InvariantCulture, "已恢复亮度至 {0}% 并清理开机恢复项", target)
                        : "已清理待恢复状态（当前设备可能不支持 WMI 亮度控制）";
                });
            });
        }

        private void OnStartButtonClick(object sender, RoutedEventArgs e)
        {
            if (_isRunning || _isBusy) return;

            int minutes;
            if (!int.TryParse(_minutesInput.Text, out minutes) || minutes < 1 || minutes > 1440)
            {
                _setupFeedbackText.Foreground = NightThemePalette.Brush(_theme.DangerStartHex);
                _setupFeedbackText.Text = "请输入 1 至 1440 之间的有效分钟数";
                return;
            }

            bool preventSleep = _preventSleepToggle.IsChecked == true;
            bool keepDisplayOn = preventSleep && (_keepDisplayCheck.IsChecked == true);
            int dimLevel = (int)Math.Round(_brightnessSlider.Value);

            _isBusy = true;
            _startButton.IsEnabled = false;
            _setupFeedbackText.Foreground = NightThemePalette.Brush(_theme.AccentTextHex);
            _setupFeedbackText.Text = "正在设置定时关机、防休眠与开机恢复...";

            Task.Run(delegate
            {
                int? liveBrightness = BrightnessService.TryGetBrightness();
                int originalToSave = _state.PendingRestore
                    ? _state.OriginalBrightness
                    : (liveBrightness.HasValue ? liveBrightness.Value : _currentSystemBrightness);

                string shutdownErr;
                bool shutdownOk = SystemActions.ScheduleShutdownSeconds(minutes * 60, out shutdownErr);
                if (!shutdownOk)
                {
                    Dispatcher.Invoke(delegate
                    {
                        _isBusy = false;
                        _startButton.IsEnabled = true;
                        _setupFeedbackText.Foreground = NightThemePalette.Brush(_theme.DangerStartHex);
                        _setupFeedbackText.Text = shutdownErr ?? "定时关机设置失败";
                    });
                    return;
                }

                bool powerOk = false;
                if (preventSleep)
                {
                    powerOk = _powerKeeper.Acquire(keepDisplayOn);
                }

                DateTime targetUtc = DateTime.UtcNow.AddMinutes(minutes);
                _state.OriginalBrightness = originalToSave;
                _state.DimBrightness = dimLevel;
                _state.LastMinutes = minutes;
                _state.PreventSleep = preventSleep;
                _state.KeepDisplayOn = keepDisplayOn;
                _state.PendingRestore = true;
                _state.TargetShutdownUtcTicks = targetUtc.Ticks;
                StateStore.Save(_state);

                bool startupOk = StartupManager.EnableRestoreOnStartup();
                bool dimOk = BrightnessService.SetBrightness(dimLevel);

                Dispatcher.Invoke(delegate
                {
                    _isBusy = false;
                    _startButton.IsEnabled = true;
                    _isRunning = true;
                    _totalDuration = TimeSpan.FromMinutes(minutes);
                    _targetShutdownLocal = targetUtc.ToLocalTime();
                    _heartbeatCounter = 0;

                    EnterRunningView(preventSleep, keepDisplayOn, powerOk, dimLevel, dimOk, originalToSave, startupOk);
                    BeginLockCountdown();
                });
            });
        }

        private void EnterRunningView(bool preventSleep, bool keepDisplayOn, bool powerOk, int dimLevel, bool dimOk, int originalBrightness, bool startupOk)
        {
            _restoreBanner.Visibility = Visibility.Collapsed;
            _setupPanel.Visibility = Visibility.Collapsed;
            _runningPanel.Visibility = Visibility.Visible;

            string prefix = (_targetShutdownLocal.Date > DateTime.Today) ? "次日 " : "";
            _runningEtaText.Text = string.Format(CultureInfo.InvariantCulture, "预计 {0}{1:HH:mm:ss} 自动关机", prefix, _targetShutdownLocal);

            if (!preventSleep)
            {
                _badgePowerText.Text = "防休眠未开启（按系统默认电源策略）";
            }
            else if (keepDisplayOn)
            {
                _badgePowerText.Text = powerOk
                    ? "防休眠已激活 · 强防 S0 待机（低亮防息屏）"
                    : "防休眠请求已尝试激活";
            }
            else
            {
                _badgePowerText.Text = powerOk
                    ? "防休眠已激活 · 允许息屏（后台保活）"
                    : "防休眠请求已尝试激活";
            }

            _badgeBrightText.Text = dimOk
                ? string.Format(CultureInfo.InvariantCulture, "屏幕亮度已压暗至 {0}%（原亮度 {1}%）", dimLevel, originalBrightness)
                : string.Format(CultureInfo.InvariantCulture, "目标暗度 {0}%（本显示器未响应 WMI 调光）", dimLevel);

            _badgeStartupText.Text = startupOk
                ? string.Format(CultureInfo.InvariantCulture, "开机自动恢复 {0}% 已注册（恢复后自动移除）", originalBrightness)
                : "开机恢复注册表写入失败，取消时仍可手动恢复";

            UpdateCountdownDisplay();
            _countdownTimer.Start();
        }

        private void BeginLockCountdown()
        {
            CancelPendingLock();
            _lockCts = new CancellationTokenSource();
            CancellationToken token = _lockCts.Token;

            Task.Run(delegate
            {
                for (int sec = 3; sec >= 1; sec--)
                {
                    if (token.IsCancellationRequested) return;
                    int s = sec;
                    Dispatcher.Invoke(delegate
                    {
                        _lockNoticeText.Text = string.Format(CultureInfo.InvariantCulture, "守护已生效，{0} 秒后自动锁屏...", s);
                    });
                    try
                    {
                        Task.Delay(1000, token).Wait(token);
                    }
                    catch
                    {
                        return;
                    }
                }

                if (token.IsCancellationRequested) return;
                Dispatcher.Invoke(delegate
                {
                    _lockNoticeText.Text = "已锁屏守护中 · 解锁后可随时取消定时";
                });
                SystemActions.LockScreenNow();
            });
        }

        private void CancelPendingLock()
        {
            if (_lockCts != null)
            {
                try { _lockCts.Cancel(); } catch { }
                try { _lockCts.Dispose(); } catch { }
                _lockCts = null;
            }
        }

        private void OnCountdownTick(object sender, EventArgs e)
        {
            if (!_isRunning) return;
            UpdateCountdownDisplay();

            // Refresh execution state heartbeat every ~30 seconds (60 ticks * 500ms)
            _heartbeatCounter++;
            if (_heartbeatCounter >= 60)
            {
                _heartbeatCounter = 0;
                _powerKeeper.Heartbeat();
            }
        }

        private void UpdateCountdownDisplay()
        {
            TimeSpan remaining = _targetShutdownLocal - DateTime.Now;
            if (remaining < TimeSpan.Zero) remaining = TimeSpan.Zero;

            int totalHours = (int)remaining.TotalHours;
            _countdownText.Text = string.Format(
                CultureInfo.InvariantCulture,
                "{0:D2}:{1:D2}:{2:D2}",
                totalHours,
                remaining.Minutes,
                remaining.Seconds);

            double trackW = _progressTrack.ActualWidth > 0 ? _progressTrack.ActualWidth : 348.0;
            double ratio = _totalDuration.TotalSeconds > 0
                ? 1.0 - (remaining.TotalSeconds / _totalDuration.TotalSeconds)
                : 1.0;
            if (ratio < 0.0) ratio = 0.0;
            if (ratio > 1.0) ratio = 1.0;
            _progressFill.Width = Math.Max(8.0, trackW * ratio);
        }

        private void OnStopButtonClick(object sender, RoutedEventArgs e)
        {
            StopAndRestoreAsync(false);
        }

        private void OnCloseButtonClick(object sender, RoutedEventArgs e)
        {
            if (_isRunning)
            {
                StopAndRestoreAsync(true);
            }
            else
            {
                this.Close();
            }
        }

        private void StopAndRestoreAsync(bool closeAfter)
        {
            if (_isBusy) return;
            _isBusy = true;
            _countdownTimer.Stop();
            CancelPendingLock();

            if (_stopButton != null) _stopButton.IsEnabled = false;
            int restoreLevel = _state.OriginalBrightness;

            Task.Run(delegate
            {
                SystemActions.CancelShutdown();
                _powerKeeper.Release();
                BrightnessService.SetBrightness(restoreLevel);
                StartupManager.DisableRestoreOnStartup();

                _state.PendingRestore = false;
                _state.TargetShutdownUtcTicks = 0;
                StateStore.Save(_state);

                int refreshed = BrightnessService.GetBrightnessOrDefault(restoreLevel);

                Dispatcher.Invoke(delegate
                {
                    _isBusy = false;
                    _isRunning = false;
                    _currentSystemBrightness = refreshed;
                    if (_stopButton != null) _stopButton.IsEnabled = true;

                    if (closeAfter)
                    {
                        this.Close();
                        return;
                    }

                    _runningPanel.Visibility = Visibility.Collapsed;
                    _setupPanel.Visibility = Visibility.Visible;
                    UpdateRestoreBannerVisibility();
                    UpdateBrightnessLabels();
                    _setupFeedbackText.Foreground = NightThemePalette.Brush(_theme.MintSuccessHex);
                    _setupFeedbackText.Text = string.Format(CultureInfo.InvariantCulture, "已取消关机、恢复亮度至 {0}% 并移除开机恢复项", restoreLevel);
                });
            });
        }

        private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _countdownTimer.Stop();
            CancelPendingLock();

            // CRITICAL: During real OS shutdown (SessionEnding), ONLY release power requests
            // so Windows shuts down cleanly while preserving the startup brightness-restore entry.
            if (_isSystemShutdown)
            {
                _powerKeeper.Release();
                return;
            }

            if (_isRunning)
            {
                _isRunning = false;
                SystemActions.CancelShutdown();
                _powerKeeper.Release();
                BrightnessService.SetBrightness(_state.OriginalBrightness);
                StartupManager.DisableRestoreOnStartup();
                _state.PendingRestore = false;
                _state.TargetShutdownUtcTicks = 0;
                StateStore.Save(_state);
            }
            else
            {
                _powerKeeper.Release();
            }
        }

        private void OnWindowKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape && !_isRunning)
            {
                this.Close();
            }
            else if (e.Key == Key.Enter && !_isRunning && !_isBusy)
            {
                OnStartButtonClick(sender, e);
            }
        }

        private void OnRootMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (e.LeftButton == MouseButtonState.Pressed)
            {
                DependencyObject src = e.OriginalSource as DependencyObject;
                while (src != null)
                {
                    if (src is ButtonBase || src is TextBox || src is Slider)
                    {
                        return;
                    }
                    src = VisualTreeHelper.GetParent(src);
                }
                try { this.DragMove(); } catch { }
            }
        }

        /// <summary>
        /// Renders the live WPF window visual to a PNG file for autonomous GUI inspection (no side effects).
        /// </summary>
        public void RenderPreviewSnapshot(string outputPath, int themeIndex, bool showRunningPreview)
        {
            ApplyTheme(themeIndex, false);
            if (showRunningPreview)
            {
                _totalDuration = TimeSpan.FromMinutes(45);
                _targetShutdownLocal = DateTime.Now.AddMinutes(32).AddSeconds(18);
                EnterRunningView(true, true, true, 5, true, 41, true);
                _countdownTimer.Stop();
                _lockNoticeText.Text = "已锁屏守护中 · 解锁后可随时取消定时";
            }
            else
            {
                _runningPanel.Visibility = Visibility.Collapsed;
                _setupPanel.Visibility = Visibility.Visible;
                _minutesInput.Text = "45";
                _brightnessSlider.Value = 5;
                _state.PendingRestore = false;
                UpdateRestoreBannerVisibility();
                UpdateEtaLabel();
                UpdateBrightnessLabels();
                UpdatePresetHighlight();
            }

            FrameworkElement visualRoot = this.Content as FrameworkElement;
            if (visualRoot == null) return;

            this.Left = -32000;
            this.Top = -32000;
            this.ShowInTaskbar = false;
            this.Show();
            this.UpdateLayout();

            if (showRunningPreview)
            {
                UpdateCountdownDisplay();
                this.UpdateLayout();
            }

            int dpi = 192; // 2x high-DPI render for crystal-clear inspection
            double scale = dpi / 96.0;
            RenderTargetBitmap rtb = new RenderTargetBitmap(
                (int)Math.Ceiling(visualRoot.ActualWidth * scale),
                (int)Math.Ceiling(visualRoot.ActualHeight * scale),
                dpi,
                dpi,
                PixelFormats.Pbgra32);
            rtb.Render(visualRoot);

            string dir = System.IO.Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            PngBitmapEncoder encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(rtb));
            using (FileStream fs = File.Create(outputPath))
            {
                encoder.Save(fs);
            }
        }

        // ==================== Custom WPF Control Templates ====================

        private static ControlTemplate BuildRoundedButtonTemplate(double radius, string hoverBgHex, string pressBgHex)
        {
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, NightThemePalette.Brush(hoverBgHex), "bd"));
            tpl.Triggers.Add(hover);

            Trigger pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(Border.BackgroundProperty, NightThemePalette.Brush(pressBgHex), "bd"));
            tpl.Triggers.Add(pressed);

            return tpl;
        }

        private static ControlTemplate BuildPillButtonTemplate(double radius)
        {
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.92, "bd"));
            hover.Setters.Add(new Setter(Border.BorderBrushProperty, NightThemePalette.Brush("#90FFFFFF"), "bd"));
            tpl.Triggers.Add(hover);

            Trigger pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(UIElement.OpacityProperty, 0.78, "bd"));
            tpl.Triggers.Add(pressed);

            return tpl;
        }

        private static ControlTemplate BuildPrimaryGradientButtonTemplate(double radius)
        {
            ControlTemplate tpl = new ControlTemplate(typeof(Button));
            FrameworkElementFactory bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            bd.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.SetValue(Border.BorderBrushProperty, NightThemePalette.Brush("#34FFFFFF"));
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            bd.AppendChild(cp);
            tpl.VisualTree = bd;

            Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.93, "bd"));
            hover.Setters.Add(new Setter(Border.BorderBrushProperty, NightThemePalette.Brush("#70FFFFFF"), "bd"));
            tpl.Triggers.Add(hover);

            Trigger pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
            pressed.Setters.Add(new Setter(UIElement.OpacityProperty, 0.82, "bd"));
            tpl.Triggers.Add(pressed);

            Trigger disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.52, "bd"));
            tpl.Triggers.Add(disabled);

            return tpl;
        }

        private static ControlTemplate BuildToggleSwitchTemplate()
        {
            ControlTemplate tpl = new ControlTemplate(typeof(CheckBox));
            FrameworkElementFactory track = new FrameworkElementFactory(typeof(Border), "track");
            track.SetValue(Border.WidthProperty, 42.0);
            track.SetValue(Border.HeightProperty, 22.0);
            track.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
            track.SetValue(Border.BackgroundProperty, NightThemePalette.Brush("#30FFFFFF"));
            track.SetValue(Border.BorderBrushProperty, NightThemePalette.Brush("#36FFFFFF"));
            track.SetValue(Border.BorderThicknessProperty, new Thickness(1));

            FrameworkElementFactory thumb = new FrameworkElementFactory(typeof(Border), "thumb");
            thumb.SetValue(Border.WidthProperty, 16.0);
            thumb.SetValue(Border.HeightProperty, 16.0);
            thumb.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
            thumb.SetValue(Border.BackgroundProperty, Brushes.White);
            thumb.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
            thumb.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            thumb.SetValue(FrameworkElement.MarginProperty, new Thickness(2.5, 0, 2.5, 0));

            track.AppendChild(thumb);
            tpl.VisualTree = track;

            Trigger checkedTrig = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            checkedTrig.Setters.Add(new Setter(Border.BackgroundProperty, new System.Windows.Data.Binding("Foreground") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent }, "track"));
            checkedTrig.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right, "thumb"));
            tpl.Triggers.Add(checkedTrig);

            return tpl;
        }

        private static ControlTemplate BuildCompactCheckTemplate()
        {
            ControlTemplate tpl = new ControlTemplate(typeof(CheckBox));
            FrameworkElementFactory row = new FrameworkElementFactory(typeof(StackPanel));
            row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);

            FrameworkElementFactory box = new FrameworkElementFactory(typeof(Border), "box");
            box.SetValue(Border.WidthProperty, 15.0);
            box.SetValue(Border.HeightProperty, 15.0);
            box.SetValue(Border.CornerRadiusProperty, new CornerRadius(4));
            box.SetValue(Border.BackgroundProperty, NightThemePalette.Brush("#24000000"));
            box.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            box.SetValue(Border.BorderThicknessProperty, new Thickness(1.3));
            box.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            box.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 7, 0));

            FrameworkElementFactory mark = new FrameworkElementFactory(typeof(System.Windows.Shapes.Path), "mark");
            mark.SetValue(System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M 2,5.5 L 4.8,8.5 L 9.5,2.5"));
            mark.SetValue(Shape.StrokeProperty, Brushes.White);
            mark.SetValue(Shape.StrokeThicknessProperty, 1.7);
            mark.SetValue(Shape.StrokeStartLineCapProperty, PenLineCap.Round);
            mark.SetValue(Shape.StrokeEndLineCapProperty, PenLineCap.Round);
            mark.SetValue(UIElement.VisibilityProperty, Visibility.Collapsed);
            mark.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            mark.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            box.AppendChild(mark);

            FrameworkElementFactory cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);

            row.AppendChild(box);
            row.AppendChild(cp);
            tpl.VisualTree = row;

            Trigger checkedTrig = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            checkedTrig.Setters.Add(new Setter(Border.BackgroundProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent }, "box"));
            checkedTrig.Setters.Add(new Setter(UIElement.VisibilityProperty, Visibility.Visible, "mark"));
            tpl.Triggers.Add(checkedTrig);

            return tpl;
        }

        private static ControlTemplate BuildSleekSliderTemplate()
        {
            const string xaml =
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>" +
                "<Grid Height='22'>" +
                "<Border Height='5' CornerRadius='2.5' Background='#28FFFFFF' VerticalAlignment='Center'/>" +
                "<Track x:Name='PART_Track'>" +
                "<Track.DecreaseRepeatButton>" +
                "<RepeatButton Command='Slider.DecreaseLarge'>" +
                "<RepeatButton.Template>" +
                "<ControlTemplate TargetType='RepeatButton'>" +
                "<Border Height='5' CornerRadius='2.5' Background='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Slider}}'/>" +
                "</ControlTemplate>" +
                "</RepeatButton.Template>" +
                "</RepeatButton>" +
                "</Track.DecreaseRepeatButton>" +
                "<Track.IncreaseRepeatButton>" +
                "<RepeatButton Command='Slider.IncreaseLarge'>" +
                "<RepeatButton.Template>" +
                "<ControlTemplate TargetType='RepeatButton'>" +
                "<Border Height='5' Background='Transparent'/>" +
                "</ControlTemplate>" +
                "</RepeatButton.Template>" +
                "</RepeatButton>" +
                "</Track.IncreaseRepeatButton>" +
                "<Track.Thumb>" +
                "<Thumb Width='16' Height='16' Cursor='Hand'>" +
                "<Thumb.Template>" +
                "<ControlTemplate TargetType='Thumb'>" +
                "<Border CornerRadius='8' Background='White' BorderThickness='2.2' BorderBrush='{Binding Foreground, RelativeSource={RelativeSource AncestorType=Slider}}'/>" +
                "</ControlTemplate>" +
                "</Thumb.Template>" +
                "</Thumb>" +
                "</Track.Thumb>" +
                "</Track>" +
                "</Grid>" +
                "</ControlTemplate>";
            return (ControlTemplate)System.Windows.Markup.XamlReader.Parse(xaml);
        }
    }
}
