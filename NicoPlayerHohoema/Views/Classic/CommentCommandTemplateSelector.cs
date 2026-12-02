using System.Reflection;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
namespace NicoPlayerHohoema.Views { public sealed class CommentCommandTemplateSelector:DataTemplateSelector {
public DataTemplate Big {get;set;}
public DataTemplate Midium {get;set;}
public DataTemplate Small {get;set;}
public DataTemplate Ue {get;set;}
public DataTemplate Naka {get;set;}
public DataTemplate Shita {get;set;}
public DataTemplate White {get;set;}
public DataTemplate Red {get;set;}
public DataTemplate Pink {get;set;}
public DataTemplate Orange {get;set;}
public DataTemplate Yellow {get;set;}
public DataTemplate Green {get;set;}
public DataTemplate Cyan {get;set;}
public DataTemplate Blue {get;set;}
public DataTemplate Purple {get;set;}
public DataTemplate Black {get;set;}
public DataTemplate White2 {get;set;}
public DataTemplate Red2 {get;set;}
public DataTemplate Pink2 {get;set;}
public DataTemplate Orange2 {get;set;}
public DataTemplate Yellow2 {get;set;}
public DataTemplate Green2 {get;set;}
public DataTemplate Cyan2 {get;set;}
public DataTemplate Blue2 {get;set;}
public DataTemplate Purple2 {get;set;}
public DataTemplate Black2 {get;set;}
protected override DataTemplate SelectTemplateCore(object item,DependencyObject container){var name=item?.ToString()??"";foreach(var p in GetType().GetRuntimeProperties()){if(string.Equals(p.Name,name,System.StringComparison.OrdinalIgnoreCase)&&p.PropertyType==typeof(DataTemplate))return (DataTemplate)p.GetValue(this);}return Midium;}
}}
