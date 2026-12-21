namespace SptLauncher;

/// <summary>Состояние сессии: выбранный сервер, профили, страницы модов.</summary>
/// <remarks>EN: Session state: selected server, profiles, mod pages.</remarks>
public sealed class AppState
{
    public static AppState I { get; } = new();

    public Settings S = Settings.Load();
    public ServerEntry? Server;
    public SptApi? Api;
    public string SptVersion = "";
    public List<string> Editions = new();
    public List<MiniProfile> Profiles = new();
    public List<ModPage> ModPages = new();
    public MiniProfile? Active;

    public bool Connected => Server != null && Api != null;
    public event Action? Changed;
    public void Notify() => Changed?.Invoke();

    public void Disconnect()
    {
        Server = null; Api = null; Active = null;
        Profiles = new(); ModPages = new(); Editions = new(); SptVersion = "";
        Notify();
    }

    /// <summary>Подключение по шагам. Возвращает null или текст ошибки.</summary>
    /// <remarks>EN: Connects step by step. Returns null or the error text.</remarks>
    public async Task<string?> ConnectAsync(ServerEntry server, IProgress<string> progress, CancellationToken ct)
    {
        var api = new SptApi(server);
        try
        {
            progress.Report(Loc.T("stepPing"));
            if (!await api.PingAsync(ct, 5))
            {
                if (!server.IsLocal) return Loc.T("errConnect", server.Name, string.IsNullOrEmpty(api.LastPingError) ? Loc.T("errNoAnswer") : api.LastPingError);
                var err = await ServerManager.EnsureRunningAsync(S, api, progress, ct);
                if (err != null) return err;
            }
            progress.Report(Loc.T("stepVersion"));
            var ver = await api.VersionAsync(ct);
            progress.Report(Loc.T("stepTypes"));
            var editions = await api.EditionsAsync(ct);
            progress.Report(Loc.T("stepProfiles"));
            var profiles = await api.ProfilesAsync(ct);
            progress.Report(Loc.T("stepMods"));
            List<ModPage> mods;
            try { mods = await api.ModPagesAsync(ct); } catch { mods = new(); } // старые серверы без mod-pages
            // EN: old servers without mod-pages

            Server = server; Api = api; SptVersion = ver; Editions = editions; Profiles = profiles; ModPages = mods; Active = null;

            // Автообновление надписи «Издание»: сервер (/launcher/v2/version) сам знает свою актуальную
            // версию/билд/коммит, так что при каждом подключении подтягиваем это в S.EditionText вместо
            // того, чтобы руками править захардкоженный SptFlavor после каждого патча SPT.
            // EN: Auto-update the "Edition" label: the server (/launcher/v2/version) always knows its current
            // version/build/commit, so on every connection we pull it into S.EditionText instead of
            // manually editing the hardcoded SptFlavor after every SPT patch.
            if (!string.IsNullOrWhiteSpace(ver) && S.EditionText != ver)
            {
                S.EditionText = ver;
                S.Save();
            }

            Notify();
            return null;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            Log.Error("Connect", ex);
            return Loc.T("errConnect", server.Name, ex.Message);
        }
    }

    public async Task RefreshProfilesAsync(CancellationToken ct = default)
    {
        if (Api == null) return;
        Profiles = await Api.ProfilesAsync(ct);
        Notify();
    }
}
