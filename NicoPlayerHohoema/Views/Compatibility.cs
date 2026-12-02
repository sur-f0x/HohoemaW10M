using System;
using Windows.UI;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Data;
using Windows.UI.Xaml.Media;
namespace NicoPlayerHohoema.Models.Niconico
{
    // Values preserved from the original Hohoema comment model.
    public enum CommentDisplayMode { Scrolling, Top, Center, Bottom }
}
namespace NicoPlayerHohoema.Models
{
    public enum NGCommentScore { None, Low, Middle, High, VeryHigh, SuperVeryHigh, UltraSuperVeryHigh }
}
namespace NicoPlayerHohoema.Modern
{
    public sealed class PlaybackRatePercentConverter : IValueConverter
    {
        public object Convert(object value, Type type, object parameter, string language)
            => ((value is double ? (double)value : 1) * 100).ToString("0", System.Globalization.CultureInfo.CurrentCulture) + "%";
        public object ConvertBack(object value, Type type, object parameter, string language) => throw new NotSupportedException();
    }
    public sealed class BooleanNegationConverter:IValueConverter
    {
        public object Convert(object value,Type type,object parameter,string language)=>!(value is bool && (bool)value);
        public object ConvertBack(object value,Type type,object parameter,string language)=>!(value is bool && (bool)value);
    }
    public sealed class BooleanVisibilityConverter:IValueConverter
    {
        public object Convert(object value,Type type,object parameter,string language)=>value is bool && (bool)value?Visibility.Visible:Visibility.Collapsed;
        public object ConvertBack(object value,Type type,object parameter,string language)=>throw new NotSupportedException();
    }
    public sealed class ColorBrushConverter:IValueConverter
    {
        public object Convert(object value,Type type,object parameter,string language)=>new SolidColorBrush(value is Color?(Color)value:Colors.Transparent);
        public object ConvertBack(object value,Type type,object parameter,string language)=>throw new NotSupportedException();
    }
}


