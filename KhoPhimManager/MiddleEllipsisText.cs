using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace KhoPhimManager;

// A single-line, width-aware renderer. Work is limited to realized DataGrid cells.
public sealed class MiddleEllipsisText : Control
{
    public static readonly DependencyProperty TextProperty=DependencyProperty.Register(nameof(Text),typeof(string),typeof(MiddleEllipsisText),
        new FrameworkPropertyMetadata("",FrameworkPropertyMetadataOptions.AffectsMeasure|FrameworkPropertyMetadataOptions.AffectsRender));
    public string Text{get=>(string?)GetValue(TextProperty)??"";set=>SetValue(TextProperty,value);}
    static MiddleEllipsisText(){
        FocusableProperty.OverrideMetadata(typeof(MiddleEllipsisText),new FrameworkPropertyMetadata(false));
        ForegroundProperty.OverrideMetadata(typeof(MiddleEllipsisText),new FrameworkPropertyMetadata(Brushes.Black,FrameworkPropertyMetadataOptions.Inherits|FrameworkPropertyMetadataOptions.AffectsRender));
    }
    FormattedText Format(string value)=>new(value,CultureInfo.CurrentUICulture,FlowDirection,
        new Typeface(FontFamily,FontStyle,FontWeight,FontStretch),FontSize,Foreground??Brushes.Black,VisualTreeHelper.GetDpi(this).PixelsPerDip);
    protected override Size MeasureOverride(Size availableSize){
        var full=Format(Text.Length==0?" ":Text);
        return new(Math.Min(availableSize.Width,Text.Length==0?0:full.WidthIncludingTrailingWhitespace),Math.Min(availableSize.Height,full.Height));
    }
    protected override void OnRender(DrawingContext dc){
        base.OnRender(dc);
        if(ActualWidth<=0||ActualHeight<=0||Text.Length==0)return;
        string display=MiddleEllipsis.Fit(Text,ActualWidth,s=>Format(s).WidthIncludingTrailingWhitespace);
        if(display.Length==0)return;
        var layout=Format(display);
        dc.PushClip(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight)));
        dc.DrawText(layout,new Point(0,Math.Max(0,(ActualHeight-layout.Height)/2)));dc.Pop();
    }
    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo){base.OnRenderSizeChanged(sizeInfo);InvalidateVisual();}
}
