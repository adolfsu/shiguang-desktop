using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

partial class Viewer
{
    Brush panelAlt, hoverBg, subtleLine, amber, amberTint, indigo, indigoTint, accentHover, badgeBg, textOnAccent, cardBorder;

    static Brush BrushOf(string hex)
    {
        var b = (Brush)new BrushConverter().ConvertFromString("#" + hex);
        if (b != null && b.CanFreeze) b.Freeze();
        return b;
    }

    static string HexOf(bool dark, string lightHex, string darkHex)
    {
        return "#" + (dark ? darkHex : lightHex);
    }

    void ApplyThemePalette()
    {
        bool d = s.Dark;
        bg = BrushOf(d ? "0D1117" : "F3F6F9");
        paper = BrushOf(d ? "161B22" : "FFFFFF");
        panelAlt = BrushOf(d ? "1C232D" : "F8FAFC");
        hoverBg = BrushOf(d ? "242D3A" : "EDF2F7");
        ink = BrushOf(d ? "F0F6FC" : "0F172A");
        muted = BrushOf(d ? "8B949E" : "64748B");
        accent = BrushOf(d ? "14B8A6" : "0D9488");
        accentHover = BrushOf(d ? "2DD4BF" : "0F766E");
        tint = BrushOf(d ? "133836" : "E6F7F5");
        line = BrushOf(d ? "2B3442" : "E2E8F0");
        subtleLine = BrushOf(d ? "212833" : "EEF2F6");
        cardBorder = BrushOf(d ? "2B3442" : "DCE4EE");
        amber = BrushOf(d ? "FBBF24" : "D97706");
        amberTint = BrushOf(d ? "382B10" : "FEF3C7");
        indigo = BrushOf(d ? "60A5FA" : "2563EB");
        indigoTint = BrushOf(d ? "172540" : "EFF6FF");
        badgeBg = BrushOf(d ? "D9111827" : "D90F172A");
        textOnAccent = Brushes.White;

        Background = bg;
        Foreground = ink;
        InstallControlTemplates(d);
    }

    ResourceDictionary[] themes=new ResourceDictionary[2];
    void Accessible(FrameworkElement item,string name,Action run) {
        item.Focusable=true;
        System.Windows.Automation.AutomationProperties.SetName(item,name);
        item.KeyDown+=(sender,e)=>{if(e.OriginalSource==item&&e.Key==Key.Enter){e.Handled=true;run();}};
    }
    void InstallControlTemplates(bool d)
    {
        var saved=themes[d?1:0];
        if(saved!=null){Resources.MergedDictionaries.Clear();Resources.MergedDictionaries.Add(saved);return;}
        string cBg = HexOf(d, "F3F6F9", "0D1117");
        string cPaper = HexOf(d, "FFFFFF", "161B22");
        string cAlt = HexOf(d, "F8FAFC", "1C232D");
        string cHover = HexOf(d, "EDF2F7", "242D3A");
        string cInk = HexOf(d, "0F172A", "F0F6FC");
        string cMuted = HexOf(d, "64748B", "8B949E");
        string cAccent = HexOf(d, "0D9488", "14B8A6");
        string cTint = HexOf(d, "E6F7F5", "133836");
        string cLink = HexOf(d, "0F766E", "5EEAD4");
        string cLine = HexOf(d, "CBD5E1", "303948");
        string cSubtle = HexOf(d, "E2E8F0", "252E3B");
        string cThumb = HexOf(d, "CBD5E1", "3B4657");
        string cThumbHover = HexOf(d, "94A3B8", "56657B");

        string xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
                    xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>

  <!-- Modern TextBox with watermark via Tag -->
  <Style TargetType='TextBox'>
    <Setter Property='Background' Value='" + cPaper + @"'/>
    <Setter Property='Foreground' Value='" + cInk + @"'/>
    <Setter Property='CaretBrush' Value='" + cAccent + @"'/>
    <Setter Property='BorderBrush' Value='" + cLine + @"'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Padding' Value='10,6,10,6'/>
    <Setter Property='VerticalContentAlignment' Value='Center'/>
    <Setter Property='SnapsToDevicePixels' Value='True'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='TextBox'>
          <Border x:Name='bd' Background='{TemplateBinding Background}'
                  BorderBrush='{TemplateBinding BorderBrush}'
                  BorderThickness='{TemplateBinding BorderThickness}'
                  CornerRadius='7' SnapsToDevicePixels='True'>
            <Grid>
              <ScrollViewer x:Name='PART_ContentHost' Margin='0' VerticalAlignment='{TemplateBinding VerticalContentAlignment}'/>
              <TextBlock x:Name='wm' Text='{TemplateBinding Tag}' Foreground='" + cMuted + @"'
                         Margin='12,0,10,0' VerticalAlignment='Center' IsHitTestVisible='False'
                         TextTrimming='CharacterEllipsis' Visibility='Collapsed'/>
            </Grid>
          </Border>
          <ControlTemplate.Triggers>
            <MultiTrigger>
              <MultiTrigger.Conditions>
                <Condition Property='Text' Value=''/>
                <Condition Property='IsKeyboardFocused' Value='False'/>
              </MultiTrigger.Conditions>
              <Setter TargetName='wm' Property='Visibility' Value='Visible'/>
            </MultiTrigger>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='bd' Property='BorderBrush' Value='" + cAccent + @"'/>
            </Trigger>
            <Trigger Property='IsKeyboardFocused' Value='True'>
              <Setter TargetName='bd' Property='BorderBrush' Value='" + cAccent + @"'/>
              <Setter TargetName='bd' Property='BorderThickness' Value='1.5'/>
            </Trigger>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter Property='Opacity' Value='0.5'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Modern ComboBox -->
  <Style TargetType='ComboBoxItem'>
    <Setter Property='Foreground' Value='" + cInk + @"'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Padding' Value='10,7,12,7'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ComboBoxItem'>
          <Border x:Name='itemBd' Background='{TemplateBinding Background}' CornerRadius='5' Margin='3,1,3,1' Padding='{TemplateBinding Padding}'>
            <ContentPresenter VerticalAlignment='Center'/>
          </Border>
          <ControlTemplate.Triggers>
            <Trigger Property='IsHighlighted' Value='True'>
              <Setter TargetName='itemBd' Property='Background' Value='" + cHover + @"'/>
            </Trigger>
            <Trigger Property='IsSelected' Value='True'>
              <Setter TargetName='itemBd' Property='Background' Value='" + cTint + @"'/>
              <Setter Property='Foreground' Value='" + cLink + @"'/>
              <Setter Property='FontWeight' Value='SemiBold'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <Style TargetType='ComboBox'>
    <Setter Property='Background' Value='" + cPaper + @"'/>
    <Setter Property='Foreground' Value='" + cInk + @"'/>
    <Setter Property='BorderBrush' Value='" + cLine + @"'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Padding' Value='10,6,28,6'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='SnapsToDevicePixels' Value='True'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ComboBox'>
          <Grid>
            <ToggleButton x:Name='toggle' Focusable='False'
                          IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'
                          ClickMode='Press'>
              <ToggleButton.Template>
                <ControlTemplate TargetType='ToggleButton'>
                  <Border x:Name='cbBd' Background='" + cPaper + @"' BorderBrush='" + cLine + @"' BorderThickness='1' CornerRadius='7'>
                    <Grid>
                      <Path x:Name='arrow' Data='M 0 0 L 4 4 L 8 0' Stroke='" + cMuted + @"' StrokeThickness='1.5'
                            StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'
                            HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,10,0'/>
                    </Grid>
                  </Border>
                  <ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'>
                      <Setter TargetName='cbBd' Property='BorderBrush' Value='" + cAccent + @"'/>
                      <Setter TargetName='cbBd' Property='Background' Value='" + cAlt + @"'/>
                      <Setter TargetName='arrow' Property='Stroke' Value='" + cAccent + @"'/>
                    </Trigger>
                    <Trigger Property='IsChecked' Value='True'>
                      <Setter TargetName='cbBd' Property='BorderBrush' Value='" + cAccent + @"'/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </ToggleButton.Template>
            </ToggleButton>
            <ContentPresenter x:Name='content' IsHitTestVisible='False'
                              Content='{TemplateBinding SelectionBoxItem}'
                              ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}'
                              Margin='{TemplateBinding Padding}'
                              VerticalAlignment='Center' HorizontalAlignment='Left'/>
            <Popup x:Name='PART_Popup' Placement='Bottom' VerticalOffset='4'
                   IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True'
                   Focusable='False' PopupAnimation='Fade'>
              <Border MinWidth='{TemplateBinding ActualWidth}' MaxHeight='340'
                      Background='" + cPaper + @"' BorderBrush='" + cLine + @"' BorderThickness='1'
                      CornerRadius='8' Padding='2,4,2,4'>
                <Border.Effect>
                  <DropShadowEffect BlurRadius='16' ShadowDepth='4' Opacity='0.18' Color='#000000'/>
                </Border.Effect>
                <ScrollViewer VerticalScrollBarVisibility='Auto'>
                  <ItemsPresenter/>
                </ScrollViewer>
              </Border>
            </Popup>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsEnabled' Value='False'>
              <Setter Property='Opacity' Value='0.5'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Modern CheckBox -->
  <Style TargetType='CheckBox'>
    <Setter Property='Foreground' Value='" + cInk + @"'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='VerticalContentAlignment' Value='Center'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='CheckBox'>
          <StackPanel Orientation='Horizontal' Background='Transparent'>
            <Border x:Name='box' Width='17' Height='17' CornerRadius='4'
                    Background='" + cPaper + @"' BorderBrush='" + cLine + @"' BorderThickness='1.5'
                    VerticalAlignment='Center' Margin='0,0,7,0'>
              <Path x:Name='check' Data='M 3 8.5 L 6.5 12 L 13 4.5' Stroke='#FFFFFF' StrokeThickness='2'
                    StrokeStartLineCap='Round' StrokeEndLineCap='Round' StrokeLineJoin='Round'
                    Visibility='Collapsed'/>
            </Border>
            <ContentPresenter VerticalAlignment='Center'/>
          </StackPanel>
          <ControlTemplate.Triggers>
            <Trigger Property='IsChecked' Value='True'>
              <Setter TargetName='box' Property='Background' Value='" + cAccent + @"'/>
              <Setter TargetName='box' Property='BorderBrush' Value='" + cAccent + @"'/>
              <Setter TargetName='check' Property='Visibility' Value='Visible'/>
            </Trigger>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='box' Property='BorderBrush' Value='" + cAccent + @"'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Flat Pill ProgressBar -->
  <Style TargetType='ProgressBar'>
    <Setter Property='Height' Value='6'/>
    <Setter Property='Background' Value='" + cSubtle + @"'/>
    <Setter Property='Foreground' Value='" + cAccent + @"'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ProgressBar'>
          <Grid x:Name='PART_Track'>
            <Border Background='{TemplateBinding Background}' CornerRadius='3'/>
            <Border x:Name='PART_Indicator' HorizontalAlignment='Left' Background='{TemplateBinding Foreground}' CornerRadius='3'/>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Modern Slim ScrollBar -->
  <Style TargetType='ScrollBar'>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Width' Value='8'/>
    <Setter Property='MinWidth' Value='8'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ScrollBar'>
          <Grid Background='Transparent'>
            <Track x:Name='PART_Track' IsDirectionReversed='True'>
              <Track.Thumb>
                <Thumb>
                  <Thumb.Template>
                    <ControlTemplate TargetType='Thumb'>
                      <Border x:Name='tb' Background='" + cThumb + @"' CornerRadius='4' Margin='1'/>
                      <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                          <Setter TargetName='tb' Property='Background' Value='" + cThumbHover + @"'/>
                        </Trigger>
                      </ControlTemplate.Triggers>
                    </ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
    <Style.Triggers>
      <Trigger Property='Orientation' Value='Horizontal'>
        <Setter Property='Width' Value='Auto'/>
        <Setter Property='MinWidth' Value='0'/>
        <Setter Property='Height' Value='8'/>
        <Setter Property='MinHeight' Value='8'/>
        <Setter Property='Template'>
          <Setter.Value>
            <ControlTemplate TargetType='ScrollBar'>
              <Grid Background='Transparent'>
                <Track x:Name='PART_Track' IsDirectionReversed='False'>
                  <Track.Thumb>
                    <Thumb>
                      <Thumb.Template>
                        <ControlTemplate TargetType='Thumb'>
                          <Border x:Name='tb' Background='" + cThumb + @"' CornerRadius='4' Margin='1'/>
                          <ControlTemplate.Triggers>
                            <Trigger Property='IsMouseOver' Value='True'>
                              <Setter TargetName='tb' Property='Background' Value='" + cThumbHover + @"'/>
                            </Trigger>
                          </ControlTemplate.Triggers>
                        </ControlTemplate>
                      </Thumb.Template>
                    </Thumb>
                  </Track.Thumb>
                </Track>
              </Grid>
            </ControlTemplate>
          </Setter.Value>
        </Setter>
      </Trigger>
    </Style.Triggers>
  </Style>

  <!-- Modern Video Slider -->
  <Style TargetType='Slider'>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='Slider'>
          <Grid VerticalAlignment='Center' Height='20'>
            <Border Height='4' Background='" + cSubtle + @"' CornerRadius='2' VerticalAlignment='Center'/>
            <Track x:Name='PART_Track'>
              <Track.DecreaseRepeatButton>
                <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
                  <RepeatButton.Template>
                    <ControlTemplate TargetType='RepeatButton'>
                      <Border Height='4' Background='" + cAccent + @"' CornerRadius='2'/>
                    </ControlTemplate>
                  </RepeatButton.Template>
                </RepeatButton>
              </Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton>
                <RepeatButton Command='Slider.IncreaseLarge' Focusable='False'>
                  <RepeatButton.Template>
                    <ControlTemplate TargetType='RepeatButton'>
                      <Border Height='4' Background='Transparent'/>
                    </ControlTemplate>
                  </RepeatButton.Template>
                </RepeatButton>
              </Track.IncreaseRepeatButton>
              <Track.Thumb>
                <Thumb Width='13' Height='13'>
                  <Thumb.Template>
                    <ControlTemplate TargetType='Thumb'>
                      <Ellipse Fill='" + cAccent + @"' Stroke='" + cPaper + @"' StrokeThickness='2'/>
                    </ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Clean DataGridColumnHeader with visible sort arrow -->
  <Style TargetType='DataGridColumnHeader'>
    <Setter Property='Background' Value='" + cAlt + @"'/>
    <Setter Property='Foreground' Value='" + cMuted + @"'/>
    <Setter Property='FontSize' Value='12'/>
    <Setter Property='FontWeight' Value='SemiBold'/>
    <Setter Property='Padding' Value='12,0,12,0'/>
    <Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='DataGridColumnHeader'>
          <Grid>
            <Border x:Name='hdrBd' Background='{TemplateBinding Background}'
                    BorderBrush='" + cSubtle + @"' BorderThickness='0,0,0,1'
                    Padding='{TemplateBinding Padding}'>
              <DockPanel LastChildFill='True'>
                <TextBlock x:Name='sortArrow' DockPanel.Dock='Right' Text='' Foreground='" + cAccent + @"'
                           FontSize='10' VerticalAlignment='Center' Margin='4,0,0,0'/>
                <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/>
              </DockPanel>
            </Border>
            <Thumb x:Name='PART_RightHeaderGripper' HorizontalAlignment='Right' Width='4' Cursor='SizeWE' Opacity='0'/>
          </Grid>
          <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'>
              <Setter TargetName='hdrBd' Property='Background' Value='" + cHover + @"'/>
              <Setter Property='Foreground' Value='" + cInk + @"'/>
            </Trigger>
            <Trigger Property='SortDirection' Value='Ascending'>
              <Setter TargetName='sortArrow' Property='Text' Value='▲'/>
              <Setter Property='Foreground' Value='" + cLink + @"'/>
            </Trigger>
            <Trigger Property='SortDirection' Value='Descending'>
              <Setter TargetName='sortArrow' Property='Text' Value='▼'/>
              <Setter Property='Foreground' Value='" + cLink + @"'/>
            </Trigger>
          </ControlTemplate.Triggers>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

  <!-- Clean ToolTip -->
  <Style TargetType='ToolTip'>
    <Setter Property='Background' Value='" + cInk + @"'/>
    <Setter Property='Foreground' Value='" + cPaper + @"'/>
    <Setter Property='BorderBrush' Value='" + cLine + @"'/>
    <Setter Property='BorderThickness' Value='1'/>
    <Setter Property='Padding' Value='10,6,10,6'/>
    <Setter Property='FontSize' Value='12'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ToolTip'>
          <Border Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}'
                  BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='6' Padding='{TemplateBinding Padding}'>
            <ContentPresenter/>
          </Border>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>

</ResourceDictionary>";

        var dict = (ResourceDictionary)XamlReader.Parse(xaml);
        Resources.MergedDictionaries.Clear();
        themes[d?1:0]=dict;
        Resources.MergedDictionaries.Add(dict);
    }

    Border CardSurface(UIElement child, int padH = 14, int padV = 12, int radius = 10, int margin = 6)
    {
        return new Border
        {
            Child = child,
            Background = paper,
            BorderBrush = cardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(radius),
            Padding = new Thickness(padH, padV, padH, padV),
            Margin = new Thickness(margin)
        };
    }

    Border Pill(string text, Brush fg, Brush bgBrush, double fontSize = 11.5, bool bold = false)
    {
        return new Border
        {
            Background = bgBrush,
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(7, 2.5, 7, 2.5),
            Margin = new Thickness(0, 0, 5, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = text,
                FontSize = fontSize,
                Foreground = fg,
                FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
    }

    Button NavButton(string icon, string text, string badgeText, Action fn, bool activeItem)
    {
        var row = new DockPanel { LastChildFill = true };
        var bar = new Border
        {
            Width = 3,
            Height = 16,
            CornerRadius = new CornerRadius(2),
            Background = activeItem ? accent : Brushes.Transparent,
            Margin = new Thickness(0, 0, 8, 0),
            VerticalAlignment = VerticalAlignment.Center
        };
        DockPanel.SetDock(bar, Dock.Left);
        row.Children.Add(bar);

        if (!string.IsNullOrEmpty(badgeText))
        {
            var badge = new Border
            {
                Background = activeItem ? (s.Dark ? BrushOf("1D4E4B") : BrushOf("CCFBF1")) : panelAlt,
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(7, 1, 7, 1),
                Margin = new Thickness(6, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = badgeText,
                    FontSize = 11,
                    FontFamily = new FontFamily("Consolas, Microsoft YaHei UI"),
                    Foreground = activeItem ? link : muted
                }
            };
            DockPanel.SetDock(badge, Dock.Right);
            row.Children.Add(badge);
        }

        if (!string.IsNullOrEmpty(icon))
        {
            var ic = new TextBlock
            {
                Text = icon,
                Width = 20,
                FontSize = 13,
                Foreground = activeItem ? link : muted,
                VerticalAlignment = VerticalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Margin = new Thickness(0, 0, 6, 0)
            };
            DockPanel.SetDock(ic, Dock.Left);
            row.Children.Add(ic);
        }

        var lbl = new TextBlock
        {
            Text = text,
            FontSize = 13.5,
            Foreground = activeItem ? link : ink,
            FontWeight = activeItem ? FontWeights.SemiBold : FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
        row.Children.Add(lbl);

        var b = new Button
        {
            Content = row,
            Background = activeItem ? tint : Brushes.Transparent,
            Foreground = activeItem ? link : ink,
            Padding = new Thickness(8, 8, 10, 8),
            Margin = new Thickness(0, 1.5, 0, 1.5),
            BorderThickness = new Thickness(0),
            Cursor = Cursors.Hand,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        var f = new FrameworkElementFactory(typeof(Border));
        f.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        f.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetBinding(FrameworkElement.MarginProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        f.AppendChild(cp);
        b.Template = new ControlTemplate(typeof(Button)) { VisualTree = f };
        b.MouseEnter += (o, e) => { if (!activeItem && b.Tag as string != "active") b.Background = hoverBg; };
        b.MouseLeave += (o, e) => { if (!activeItem && b.Tag as string != "active") b.Background = Brushes.Transparent; };
        b.Click += (o, e) => fn();
        b.ToolTip = text;
        return b;
    }

    Button SegButton(string text, bool activeSeg, Action fn)
    {
        var b = new Button
        {
            Content = text,
            Padding = new Thickness(12, 5.5, 12, 5.5),
            Margin = new Thickness(1),
            FontSize = 12.5,
            FontWeight = activeSeg ? FontWeights.SemiBold : FontWeights.Normal,
            Background = activeSeg ? paper : Brushes.Transparent,
            Foreground = activeSeg ? link : muted,
            BorderBrush = activeSeg ? cardBorder : Brushes.Transparent,
            BorderThickness = new Thickness(activeSeg ? 1 : 0),
            Cursor = Cursors.Hand
        };
        var f = new FrameworkElementFactory(typeof(Border));
        f.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
        f.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        f.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        f.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        cp.SetBinding(FrameworkElement.MarginProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        f.AppendChild(cp);
        b.Template = new ControlTemplate(typeof(Button)) { VisualTree = f };
        b.MouseEnter += (o, e) => { if (!activeSeg) b.Foreground = ink; };
        b.MouseLeave += (o, e) => { if (!activeSeg) b.Foreground = muted; };
        b.Click += (o, e) => fn();
        return b;
    }

    Border SegmentedGroup(params UIElement[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        foreach (var btn in buttons) row.Children.Add(btn);
        return new Border
        {
            Background = panelAlt,
            BorderBrush = line,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(8),
            Padding = new Thickness(2),
            Margin = new Thickness(3, 0, 3, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = row
        };
    }

    Border InteractiveRow(UIElement content, Action onClick, string tooltip)
    {
        var bd = new Border
        {
            Child = content,
            Background = Brushes.Transparent,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 5, 8, 5),
            Margin = new Thickness(0, 1, 0, 1),
            Cursor = Cursors.Hand,
            ToolTip = tooltip
        };
        bd.MouseEnter += (o, e) => bd.Background = hoverBg;
        bd.MouseLeave += (o, e) => bd.Background = Brushes.Transparent;
        Accessible(bd,tooltip,onClick);
        bd.MouseLeftButtonUp += (o, e) => { onClick(); e.Handled = true; };
        return bd;
    }

    void StyleCleanButton(Button b, bool strong, bool selected)
    {
        b.Background = strong ? accent : selected ? tint : paper;
        b.Foreground = strong ? textOnAccent : selected ? link : ink;
        b.BorderBrush = strong ? accent : selected ? (s.Dark ? BrushOf("1D5C57") : BrushOf("99F6E4")) : cardBorder;
        b.BorderThickness = new Thickness(strong ? 0 : 1);
        var f = new FrameworkElementFactory(typeof(Border));
        f.SetValue(Border.CornerRadiusProperty, new CornerRadius(7));
        f.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        f.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        f.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        cp.SetBinding(FrameworkElement.MarginProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        f.AppendChild(cp);
        b.Template = new ControlTemplate(typeof(Button)) { VisualTree = f };
        b.MouseEnter += (o, e) =>
        {
            if (strong) b.Background = accentHover;
            else if (!selected) b.Background = hoverBg;
        };
        b.MouseLeave += (o, e) =>
        {
            b.Background = strong ? accent : selected ? tint : paper;
        };
    }
}
