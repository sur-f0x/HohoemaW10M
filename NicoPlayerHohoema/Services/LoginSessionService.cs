using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NiconicoDiagnostics.Core;
using Windows.Security.Cryptography;
using Windows.Security.Cryptography.DataProtection;
using Windows.Storage;
using Windows.Web.Http.Filters;
namespace NicoPlayerHohoema.Modern
{
    public sealed class LoginSessionService
    {
        public static LoginSessionService Current { get; } = new LoginSessionService();
        readonly SemaphoreSlim gate = new SemaphoreSlim(1, 1);
        const string FileName = "niconico-session.bin";

        public SessionIdentity Identity { get; private set; }
        public bool Remembered { get; private set; }
        public int Revision { get; private set; }
        public string Status { get; private set; } = "未ログイン";
        public event EventHandler Changed;
        void SetStatus(string text) { Status = text; Changed?.Invoke(this, EventArgs.Empty); }
        static void UpdatePlatformCookie(string value)
        {
            try
            {
                using (var filter = new HttpBaseProtocolFilter())
                {
                    foreach (var host in new[] { "www.nicovideo.jp", "account.nicovideo.jp", "nvapi.nicovideo.jp" })
                    {
                        var cookies = filter.CookieManager.GetCookies(new Uri("https://" + host + "/"));
                        foreach (var cookie in cookies.ToArray())
                            if (cookie.Name == "user_session" || cookie.Name == "user_session_secure")
                                filter.CookieManager.DeleteCookie(cookie);
                    }
                    if (value != null)
                        filter.CookieManager.SetCookie(new Windows.Web.Http.HttpCookie("user_session", ".nicovideo.jp", "/") {
                            Value = value, Secure = true, HttpOnly = true
                        });
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Platform Cookie sync failed: " + ex.GetType().Name); }
        }
        async Task DeleteSavedAsync()
        {
            foreach (var name in new[] { FileName, FileName + ".tmp" })
            {
                var file = await ApplicationData.Current.LocalFolder.TryGetItemAsync(name);
                if (file != null) await file.DeleteAsync(StorageDeleteOption.PermanentDelete);
            }
        }
        async Task SaveAsync(string value)
        {
            var protector = new DataProtectionProvider("LOCAL=user");
            var bytes = CryptographicBuffer.ConvertStringToBinary(value, BinaryStringEncoding.Utf8);
            var encrypted = await protector.ProtectAsync(bytes);
            var file = await ApplicationData.Current.LocalFolder.CreateFileAsync(FileName + ".tmp", CreationCollisionOption.ReplaceExisting);
            await FileIO.WriteBufferAsync(file, encrypted);
            await file.RenameAsync(FileName, NameCollisionOption.ReplaceExisting);
        }
        void Commit(string value, SessionIdentity identity, bool remember)
        {
            NiconicoCookieSession.Shared.Install(value);
            UpdatePlatformCookie(NiconicoCookieSession.Normalize(value));

            Identity = identity;
            Remembered = remember;
            Revision++;
            SetStatus("ログイン中 — " + identity.Nickname + (identity.IsPremium ? "（プレミアム）" : ""));
        }
        public async Task LoginAsync(string input, bool remember)
        {
            string value = NiconicoCookieSession.NormalizeCredential(input);
            await gate.WaitAsync();
            try
            {
                SetStatus("Cookieを確認しています...");
                SessionIdentity identity;
                using (var client = new CookieLoginClient())
                {
                    identity = await client.ValidateAsync(value);
                    value = client.ValidatedCredential;
                }
                // Persist before switching the active account, so failed storage
                // cannot leave a previous account silently saved for next launch.
                if (remember) await SaveAsync(value); else await DeleteSavedAsync();
                Commit(value, identity, remember);
            }
            catch
            {
                SetStatus(Identity == null ? "未ログイン" : "ログイン中 — " + Identity.Nickname);
                throw;
            }
            finally { gate.Release(); }
        }
        public async Task RestoreAsync()
        {
            await gate.WaitAsync();
            try
            {
                if (Identity != null) return;
                NiconicoCookieSession.Shared.Clear();
                UpdatePlatformCookie(null);
                var file = await ApplicationData.Current.LocalFolder.TryGetItemAsync(FileName) as StorageFile;
                if (file == null) return;
                SetStatus("保存したCookieを確認しています...");
                var encrypted = await FileIO.ReadBufferAsync(file);
                var bytes = await new DataProtectionProvider().UnprotectAsync(encrypted);
                string value = NiconicoCookieSession.NormalizeCredential(CryptographicBuffer.ConvertBinaryToString(BinaryStringEncoding.Utf8, bytes));
                SessionIdentity identity;
                using (var client = new CookieLoginClient())
                {
                    identity = await client.ValidateAsync(value);
                    value = client.ValidatedCredential;
                }
                await SaveAsync(value);
                Commit(value, identity, true);
            }
            catch (CookieLoginException)
            {
                try { await DeleteSavedAsync(); } catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Expired Cookie cleanup failed: " + ex.GetType().Name); }
                SetStatus("保存したCookieは期限切れか無効です。ログインし直してください。");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Cookie restore failed: " + ex.GetType().Name);
                SetStatus("保存したログイン状態を確認できませんでした。再接続を試してください。");
            }
            finally { gate.Release(); }
        }
        public async Task SetRememberedAsync(bool remember)
        {
            await gate.WaitAsync();
            try
            {
                if (Identity == null || remember == Remembered) return;
                if (remember)
                {
                    var cookie = NiconicoCookieSession.Shared.Cookies.GetCookies(new Uri("https://www.nicovideo.jp/"))["user_session"];
                    if (cookie == null) throw new CookieLoginException("Cookieを再入力してログインしてください。");
                    await SaveAsync(NiconicoCookieSession.Shared.Cookies.GetCookieHeader(new Uri("https://www.nicovideo.jp/")));
                }
                else await DeleteSavedAsync();
                Remembered = remember;
                SetStatus("ログイン中 — " + Identity.Nickname);
            }
            finally { gate.Release(); }
        }
        public async Task LogoutAsync()
        {
            await gate.WaitAsync();
            try
            {
                await DeleteSavedAsync();
                NiconicoCookieSession.Shared.Clear();
                UpdatePlatformCookie(null);

                Identity = null;
                Remembered = false;
                Revision++;
                SetStatus("ログアウトしました");
            }
            finally { gate.Release(); }
        }
    }
}
