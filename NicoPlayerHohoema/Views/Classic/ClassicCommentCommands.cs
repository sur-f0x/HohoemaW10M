using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows.Input;
namespace NicoPlayerHohoema.Views
{
    public sealed class ClassicCommentCommands : INotifyPropertyChanged
    {
        public string[] SizeCommandItems { get; } = { "small", "medium", "big" };
        public string[] AlingmentCommandItems { get; } = { "ue", "naka", "shita" };
        public string[] ColorCommandItems { get; } = { "white", "red", "pink", "orange", "yellow", "green", "cyan", "blue", "purple", "black" };
        public string[] ColorPremiumCommandItems { get; } = { "white2", "red2", "pink2", "orange2", "yellow2", "green2", "cyan2", "blue2", "purple2", "black2" };
        public ClassicNotifyValue<string> SizeSelectedItem { get; } = new ClassicNotifyValue<string> { Value = "medium" };
        public ClassicNotifyValue<string> AlingmentSelectedItem { get; } = new ClassicNotifyValue<string> { Value = "naka" };
        public ClassicNotifyValue<string> ColorSelectedItem { get; } = new ClassicNotifyValue<string> { Value = "white" };
        public ClassicNotifyValue<bool> IsAnonymousComment { get; } = new ClassicNotifyValue<bool> { Value = true };
        public ClassicNotifyValue<bool> CanChangeAnonymity { get; } = new ClassicNotifyValue<bool> { Value = true };
        public bool IsPremiumUser => NicoPlayerHohoema.Modern.LoginSessionService.Current.Identity?.IsPremium == true;
        public ICommand ResetAllCommand { get; }
        public event PropertyChangedEventHandler PropertyChanged;
        public event Action Changed;
        public ClassicCommentCommands()
        {
            PropertyChangedEventHandler update = (s, e) => Changed?.Invoke();
            SizeSelectedItem.PropertyChanged += update; AlingmentSelectedItem.PropertyChanged += update;
            ColorSelectedItem.PropertyChanged += update; IsAnonymousComment.PropertyChanged += update;
            ResetAllCommand = new ClassicCommand(_ => { SizeSelectedItem.Value = "medium"; AlingmentSelectedItem.Value = "naka"; ColorSelectedItem.Value = "white"; IsAnonymousComment.Value = CanChangeAnonymity.Value; return Task.CompletedTask; });
        }
        public void Refresh(bool anonymous)
        {
            CanChangeAnonymity.Value = anonymous;
            if (!anonymous) IsAnonymousComment.Value = false;
            if (!IsPremiumUser && (ColorSelectedItem.Value ?? "").EndsWith("2")) ColorSelectedItem.Value = "white";
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsPremiumUser)));
        }
        public string[] Commands => ((IsAnonymousComment.Value && CanChangeAnonymity.Value ? "184 " : "")
            + (SizeSelectedItem.Value ?? "medium") + " " + (AlingmentSelectedItem.Value ?? "naka") + " " + (ColorSelectedItem.Value ?? "white"))
            .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
    }
}

