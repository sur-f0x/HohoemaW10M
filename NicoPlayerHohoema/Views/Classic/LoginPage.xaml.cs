using System;
using System.Windows.Input;
using NicoPlayerHohoema.Modern;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;
namespace NicoPlayerHohoema.Views
{
    public sealed partial class ClassicLoginPage : Page
    {
        public ClassicLoginState Model { get; } = new ClassicLoginState();
        public ClassicLoginPage()
        {
            Resources["BooleanToVisibility"] = new BooleanVisibilityConverter();
            Resources["BoolNegation"] = new BooleanNegationConverter();
            Resources["TitleBarDummyHeight"] = 0.0;
            InitializeComponent();
            Model.TryLoginCommand = new ClassicCommand(async _ =>
            {
                Model.NowProcessLoggedIn.Value = true;
                Model.IsAuthoricationFailed.Value = false;
                Model.IsServiceUnavailable.Value = false;
                try
                {
                    await LoginSessionService.Current.LoginAsync(Password.Password, Model.IsRememberPassword.Value);
                }
                catch (NiconicoDiagnostics.Core.CookieLoginException ex)
                {
                    Model.LoginErrorText.Value = ex.Message;
                    Model.IsAuthoricationFailed.Value = true;
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("Cookie login failed: " + ex.GetType().Name);
                    Model.LoginErrorText.Value = "接続または保存に失敗しました。通信状態を確認して再試行してください。";
                    Model.IsAuthoricationFailed.Value = true;
                }
                finally
                {
                    Password.Password = "";
                    Model.Password.Value = "";
                    Model.NowProcessLoggedIn.Value = false;
                }
            });
            Model.RestoreLoginCommand = new ClassicCommand(async _ =>
            {
                Model.NowProcessLoggedIn.Value = true;
                try { await LoginSessionService.Current.RestoreAsync(); }
                finally { Model.NowProcessLoggedIn.Value = false; }
            });
            Model.IsRememberPassword.PropertyChanged += async (s, e) =>
            {
                var session = LoginSessionService.Current;
                if (Model.NowProcessLoggedIn.Value || session.Identity == null) return;
                Model.NowProcessLoggedIn.Value = true;
                try { await session.SetRememberedAsync(Model.IsRememberPassword.Value); }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("Cookie persistence update failed: " + ex.GetType().Name);
                    Model.IsRememberPassword.Value = session.Remembered;
                    Model.LoginErrorText.Value = "ログイン状態の保存設定を変更できませんでした。";
                    Model.IsAuthoricationFailed.Value = true;
                }
                finally { Model.NowProcessLoggedIn.Value = false; }
            };
            Unloaded += (s, e) => { Password.Password = ""; Model.Password.Value = ""; };
            DataContext = Model;
            LoginSessionService.Current.Changed += (s, e) => Model.Status.Value = LoginSessionService.Current.Status;
            Loaded += (s, e) =>
            {
                Model.Status.Value = LoginSessionService.Current.Status;
                if (LoginSessionService.Current.Identity != null)
                    Model.IsRememberPassword.Value = LoginSessionService.Current.Remembered;
            };
        }
    }
    public sealed class ClassicLoginState
    {
        public ClassicNotifyValue<bool> NowProcessLoggedIn { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsAuthoricationFailed { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsServiceUnavailable { get; } = new ClassicNotifyValue<bool>();
        public ClassicNotifyValue<bool> IsRememberPassword { get; } = new ClassicNotifyValue<bool> { Value = true };
        public ClassicNotifyValue<string> Mail { get; } = new ClassicNotifyValue<string> { Value = "user_session" };
        public ClassicNotifyValue<string> Password { get; } = new ClassicNotifyValue<string>();
        public ClassicNotifyValue<string> LoginErrorText { get; } = new ClassicNotifyValue<string>();
        public ClassicNotifyValue<string> Status { get; } = new ClassicNotifyValue<string> { Value = "未ログイン" };
        public ICommand TryLoginCommand { get; set; }
        public ICommand RestoreLoginCommand { get; set; }
        public string VersionText
        {
            get
            {
                var version = Windows.ApplicationModel.Package.Current.Id.Version;
                return version.Major + "." + version.Minor + "." + version.Build + "." + version.Revision;
            }
        }
    }
}
