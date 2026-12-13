using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace OctoglowSender;

internal sealed class LightDuoSignInException(string message) : InvalidOperationException(message);

internal static class LightDuoDeviceApi
{
    private sealed class Session
    {
        internal readonly SemaphoreSlim Gate = new(1, 1);
        internal readonly SemaphoreSlim LedGate = new(1, 1);
        internal readonly HttpClient Client = new(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate }) { Timeout = TimeSpan.FromSeconds(4) };
        internal string Cookie = "", Refused = "";
        internal string VerifiedOrigin = "";
        internal long VerifiedAt;
    }
    private static readonly ConcurrentDictionary<string, Session> Sessions = new(StringComparer.Ordinal);
    private static Session For(DeviceDescriptor device) => Sessions.GetOrAdd(device.Id, _ => new());
    internal static Uri Origin(DeviceDescriptor d)
    {
        var saved = LightDuoSettings.Find(d.Id);
        var address = saved?.Address is { Length: > 0 } a ? a : d.Address;
        if (string.IsNullOrWhiteSpace(address)) throw new InvalidOperationException("Light Duo: no address.");
        return new UriBuilder("http", address, saved?.Port ?? (d.Port > 0 ? d.Port : 80)).Uri;
    }
    private static async Task<HttpResponseMessage> Core(Session s, Uri origin, HttpMethod method, string path, byte[]? body, string? contentType, CancellationToken token)
    {
        using var request = new HttpRequestMessage(method, new Uri(origin, path));
        if (body is not null) { request.Content = new ByteArrayContent(body); request.Content.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType!); }
        if (s.Cookie.Length > 0) request.Headers.TryAddWithoutValidation("Cookie", s.Cookie);
        using var uploadClient = path == "/swupdateupload" ? new HttpClient(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false }) { Timeout = TimeSpan.FromMinutes(3) } : null;
        var response = await (uploadClient ?? s.Client).SendAsync(request, token);
        if (response.Headers.TryGetValues("Set-Cookie", out var values))
        {
            var cookie = values.Select(x => x.Split(';')[0]).FirstOrDefault(x => x.StartsWith("sc_tok=", StringComparison.Ordinal));
            if (cookie is not null) s.Cookie = cookie;
        }
        return response;
    }
    private static async Task Verify(Session s, DeviceDescriptor d, Uri origin, CancellationToken token)
    {
        if (s.VerifiedOrigin == origin.AbsoluteUri && Environment.TickCount64 - s.VerifiedAt < 10000) return;
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(origin, "/authstate"));
        using var response = await s.Client.SendAsync(request, token);
        var auth = DuoAuthState.Read(await Success(response, token));
        auth.EnsureDevice(d);
        s.VerifiedOrigin = origin.AbsoluteUri; s.VerifiedAt = Environment.TickCount64;
    }
    internal static async Task<string> SendAsync(DeviceDescriptor device, HttpMethod method, string path, HttpContent? content, CancellationToken token, bool authenticate = true)
    {
        if (device.Kind != DeviceKind.LightDuo) throw new ArgumentException("Expected a Light Duo.");
        using (content)
        {
            var bytes = content is null ? null : await content.ReadAsByteArrayAsync(token);
            var type = content?.Headers.ContentType?.ToString(); var s = For(device);
            await s.Gate.WaitAsync(token);
            try
            {
                var origin = Origin(device);
                if (authenticate) await Verify(s, device, origin, token);
                if(authenticate){var current=LightDuoSettings.Find(device.Id);if(current is null||current.Disconnected||string.IsNullOrEmpty(current.PasswordEncrypted)&&string.IsNullOrEmpty(current.SessionEncrypted)){s.Cookie="";throw new LightDuoSignInException(AppStrings.IsEnglish?"Sign in to Light Duo.":"Autentifică-te pe Light Duo.");}}
                if (authenticate && s.Cookie.Length == 0)
                {
                    var saved = LightDuoSettings.Find(device.Id);
                    if (saved?.SessionEncrypted is { Length: > 0 }) s.Cookie = LightDuoSettings.Unprotect(saved.SessionEncrypted);
                }
                using var first = await Core(s, origin, method, path, bytes, type, token);
                if (authenticate && first.StatusCode == HttpStatusCode.Unauthorized)
                {
                    s.Cookie = "";
                    await Login(s, device, origin, token);
                    using var retry = await Core(s, origin, method, path, bytes, type, token);
                    return await Success(retry, token);
                }
                var result = await Success(first, token);
                if (first.Headers.Contains("Set-Cookie") && s.Cookie.Length > 0) LightDuoSettings.Update(device.Id, x => x.SessionEncrypted = LightDuoSettings.Protect(s.Cookie));
                return result;
            }
            finally { s.Gate.Release(); }
        }
    }
    private static async Task Login(Session s, DeviceDescriptor d, Uri origin, CancellationToken token)
    {
        var saved = LightDuoSettings.Find(d.Id);
        var password = LightDuoSettings.Unprotect(saved?.PasswordEncrypted ?? "");
        var fingerprint = (saved?.User ?? "") + "|" + (saved?.PasswordEncrypted ?? "");
        if (string.IsNullOrEmpty(saved?.User) || password.Length == 0 || s.Refused == fingerprint)
            throw new LightDuoSignInException(AppStrings.IsEnglish ? "Sign in to this Light Duo." : "Autentifică-te pe acest Light Duo.");
        using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["user"] = saved.User, ["pass"] = password });
        using var response = await Core(s, origin, HttpMethod.Post, "/login", await form.ReadAsByteArrayAsync(token), form.Headers.ContentType!.ToString(), token);
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            s.Refused = fingerprint;
            throw new LightDuoSignInException(AppStrings.IsEnglish ? "Light Duo rejected the account. Check your username and password." : "Light Duo a respins contul. Verifică utilizatorul și parola.");
        }
        await Success(response, token);
        if (s.Cookie.Length == 0) throw new LightDuoSignInException("Light Duo did not return a session.");
        LightDuoSettings.Update(d.Id, x => x.SessionEncrypted = LightDuoSettings.Protect(s.Cookie));
        AppLog.WriteLightDuo(d.Id, "[AUTH] " + (AppStrings.IsEnglish ? "Signed in." : "Autentificare reușită."));
    }
    internal static async Task SignInAsync(DeviceDescriptor d, string user, string password, bool setup, CancellationToken token, Uri? originOverride=null)
    {
        var s = For(d); await s.Gate.WaitAsync(token);
        try
        {
            var origin=originOverride??Origin(d);await Verify(s, d, origin, token);
            s.Cookie = "";
            using var form = new FormUrlEncodedContent(new Dictionary<string, string> { ["user"] = user, ["pass"] = password });
            using var response = await Core(s, origin, HttpMethod.Post, setup ? "/authsetup" : "/login", await form.ReadAsByteArrayAsync(token), form.Headers.ContentType!.ToString(), token);
            await Success(response, token);
            if (s.Cookie.Length == 0) throw new LightDuoSignInException("Light Duo did not return a session.");
            if(LightDuoSettings.Find(d.Id) is null)ConfigStore.Update(c=>c.LightDuoDevices.Add(new(){Id=d.Id,Address=origin.Host,Port=origin.Port}));
            LightDuoSettings.Update(d.Id, x => { x.Disconnected=false;if(originOverride is not null){x.Address=origin.Host;x.Port=origin.Port;}x.User = user; x.PasswordEncrypted = LightDuoSettings.Protect(password); x.SessionEncrypted = LightDuoSettings.Protect(s.Cookie); });
            s.Refused = "";
            AppLog.WriteLightDuo(d.Id, "[AUTH] " + (AppStrings.IsEnglish ? "Signed in." : "Autentificare reușită."));
        }
        finally { s.Gate.Release(); }
    }
    internal static void ForgetAllSessions(){foreach(var s in Sessions.Values){s.Cookie="";s.Refused="";}Sessions.Clear();LightDuoSettings.ForgetCache();}
    internal static async Task DisconnectAsync(DeviceDescriptor device,CancellationToken token=default)
    {
        var s=For(device);var saved=LightDuoSettings.Find(device.Id);string cookie=s.Cookie.Length>0?s.Cookie:LightDuoSettings.Unprotect(saved?.SessionEncrypted??"");
        LightDuoSettings.Update(device.Id,x=>{x.Disconnected=true;x.PasswordEncrypted="";x.SessionEncrypted="";});LightDuoRuntime.DisconnectDevice(device.Id);
        await s.Gate.WaitAsync(token);try{var origin=Origin(device);await Verify(s,device,origin,token);s.Cookie=cookie;if(cookie.Length>0){using var stop=await Core(s,origin,HttpMethod.Post,"/telemetry/frame",System.Text.Encoding.UTF8.GetBytes("active=0&errors=0"),"application/x-www-form-urlencoded",token);using var logout=await Core(s,origin,HttpMethod.Post,"/logout",[],"application/x-www-form-urlencoded",token);}}catch(HttpRequestException){}catch(TaskCanceledException){}finally{s.Cookie=s.Refused="";s.Gate.Release();}
    }
    internal static void Invalidate(DeviceDescriptor d)
    {
        var s = For(d); s.Cookie = ""; s.Refused = "";
        LightDuoSettings.Update(d.Id, x => x.SessionEncrypted = "");
    }
    private static async Task<string> Success(HttpResponseMessage response, CancellationToken token)
    {
        var text = await response.Content.ReadAsStringAsync(token);
        if (response.IsSuccessStatusCode) return text;
        string message = $"Light Duo: HTTP {(int)response.StatusCode}";
        try { var n = JsonNode.Parse(text); message = n?["err"]?.GetValue<string>() ?? message; if (n?["locked"]?.GetValue<bool>() == true) message = AppStrings.IsEnglish ? "Sign-in is locked. Restart Light Duo before trying again." : "Autentificarea este blocată. Repornește Light Duo înainte de a încerca din nou."; }
        catch (JsonException) { }
        throw new HttpRequestException(message, null, response.StatusCode);
    }
    internal static async Task<DuoAuthState> AuthStateAsync(DeviceDescriptor device, CancellationToken token = default)
    {
        var state = DuoAuthState.Read(await GetAsync(device, "/authstate", token, auth: false));
        state.EnsureDevice(device);
        return state;
    }
    internal static Task<string> GetAsync(DeviceDescriptor d, string path, CancellationToken token = default, bool auth = true) => SendAsync(d, HttpMethod.Get, path, null, token, auth);
    internal static Task<string> PostAsync(DeviceDescriptor d, string path, IEnumerable<KeyValuePair<string, string>> values, CancellationToken token = default) => SendAsync(d, HttpMethod.Post, path, new FormUrlEncodedContent(values), token);
    internal static async Task<ClockDeviceState> FullStateAsync(DeviceDescriptor d, CancellationToken token)
    {
        var root = JsonNode.Parse(await GetAsync(d, "/state", token))!.AsObject();
        root["ap"] = root["isAp"]?.DeepClone(); root["defaultStartMode"] = root["startMode"]?.DeepClone();
        root["wifiConnected"] = !string.IsNullOrEmpty(root["ssid"]?.GetValue<string>()); root["connectedSsid"] = root["ssid"]?.DeepClone();
        root["led"] = JsonNode.Parse(await GetAsync(d, "/led/state", token));
        string ir;
        try { ir=await GetAsync(d,"/ir/settings",token); }
        catch(HttpRequestException error) when(error.StatusCode==System.Net.HttpStatusCode.NotFound)
        { ir=await GetAsync(d,"/ir/state",token); }
        root["irEnabled"] = JsonNode.Parse(ir)?["enabled"]?.DeepClone();
        using var json = JsonDocument.Parse(root.ToJsonString()); return new ClockDeviceState(json.RootElement);
    }
    internal static async Task UpdateLedsAsync(DeviceDescriptor d, Action<DuoLeds> edit, bool commit, CancellationToken token)
    {
        var s = For(d); await s.LedGate.WaitAsync(token);
        try
        {
            var leds = DuoLeds.Read(await GetAsync(d, "/led/state", token)); edit(leds);
            await PostAsync(d, "/led/settings", leds.Form(commit), token);
            if (commit) AppLog.WriteLightDuo(d.Id, "[SETTINGS] " + (AppStrings.IsEnglish ? "LED settings saved." : "Setări LED salvate."));
        }
        finally { s.LedGate.Release(); }
    }
}
