using System;
using System.Collections.Generic;
using NiconicoDiagnostics.Core;
using Newtonsoft.Json.Linq;
using Windows.Web.Http;
using Windows.Web.Http.Filters;
namespace NicoPlayerHohoema.Modern
{
    sealed class LiveDeliveryHttp : IDisposable
    {
        readonly HttpBaseProtocolFilter filter=new HttpBaseProtocolFilter();
        readonly List<HttpCookie> cookies=new List<HttpCookie>();
        public HttpClient Client {get;}
        public LiveDeliveryHttp(JObject stream)
        {
            try{
                foreach(var item in LiveDeliveryCookie.Parse(stream)){
                    var cookie=new HttpCookie(item.Name,"."+item.Domain,item.Path){Value=item.Value,Secure=true,HttpOnly=true};
                    if(!filter.CookieManager.SetCookie(cookie))throw new InvalidOperationException("Live delivery cookie rejected.");
                    cookies.Add(cookie);
                }
                Client=new HttpClient(filter);
                Client.DefaultRequestHeaders.TryAppendWithoutValidation("User-Agent","niconico.py");
                Client.DefaultRequestHeaders.TryAppendWithoutValidation("Origin","https://live.nicovideo.jp");
                Client.DefaultRequestHeaders.Referer=new Uri("https://live.nicovideo.jp/");
            }catch{Dispose();throw;}
        }
        public void Dispose()
        {
            foreach(var cookie in cookies){try{filter.CookieManager.DeleteCookie(cookie);}catch{}}
            cookies.Clear();Client?.Dispose();filter.Dispose();
        }
    }
}
