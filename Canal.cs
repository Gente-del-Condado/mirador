using System;
using System.Text.RegularExpressions;
using System.Net.Http;
using System.Threading.Tasks;
using System.Globalization;

static class Canal {
    static readonly HttpClient http = new HttpClient { Timeout = TimeSpan.FromSeconds(7) };
    public static string Nombre(string input) {
        string s = Regex.Replace(input.Trim().ToLowerInvariant(), @"^(?:(?:https?://)?(?:www\.)?twitch\.tv/|@)", "").TrimEnd('/');
        return Regex.IsMatch(s, @"^[a-z0-9_]{1,25}$") ? s : "";
    }
    public static string Leer(string raw, string canal) {
        string s = raw.Trim();
        if (s.Equals(canal + " is offline", StringComparison.OrdinalIgnoreCase)) return "—";
        int n;
        return int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out n) ? n.ToString() : "?";
    }
    [System.Runtime.Serialization.DataContract]
    class Usuario {
        [System.Runtime.Serialization.DataMember(IsRequired=true)] public string login {get;set;}
        [System.Runtime.Serialization.DataMember(IsRequired=true)] public Directo stream {get;set;}
    }
    [System.Runtime.Serialization.DataContract]
    class Directo {
        [System.Runtime.Serialization.DataMember(IsRequired=true)] public int viewersCount {get;set;}
    }
    public static string LeerIvr(string raw,string canal) {
        var parser=new System.Runtime.Serialization.Json.DataContractJsonSerializer(typeof(Usuario[]));
        using(var input=new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes(raw))){
            var users=(Usuario[])parser.ReadObject(input);
            if(users==null || users.Length!=1 || users[0]==null || !string.Equals(users[0].login,canal,StringComparison.OrdinalIgnoreCase))return "?";
            var stream=users[0].stream;
            return stream==null?"—":stream.viewersCount<0?"?":stream.viewersCount.ToString(CultureInfo.InvariantCulture);
        }
    }
    static Canal(){
        System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Mirador/1.6.1");
    }
    public static async Task<Tuple<string,string>> Consultar(string canal, System.Threading.CancellationToken token,Twitch twitch) {
        string log="Twitch · Sin sesión\n";
        if(twitch.Conectado){
            try {
                string numero=await twitch.Consultar(canal,token);
                return Tuple.Create(numero,"Twitch Helix · "+(numero=="—"?"Sin directo":numero+" espectadores"));
            } catch(InvalidOperationException ex){log="Twitch · "+ex.Message+"\n";}
              catch(Exception){log="Twitch · Sin respuesta válida\n";}
        }
        foreach(bool backup in new[]{false,true}){
            token.ThrowIfCancellationRequested();
            log+=(backup?"IVR":"DecAPI")+" · ";
            try {
                string url=backup?"https://api.ivr.fi/v2/twitch/user?login=":"https://decapi.me/twitch/viewercount/";
                using(var r=await http.GetAsync(url+canal,token)){
                    if(!r.IsSuccessStatusCode){log+="HTTP "+(int)r.StatusCode+"\n";continue;}
                    string raw=await r.Content.ReadAsStringAsync();
                    string n=backup?LeerIvr(raw,canal):Leer(raw,canal);
                    if(n!="?")return Tuple.Create(n,log+(n=="—"?"Sin directo":n+" espectadores"));
                    log+=raw.Trim()=="[]"?"Canal no encontrado\n":"Respuesta inesperada\n";
                }
            } catch(TaskCanceledException){log+="Tiempo de espera agotado\n";}
              catch(Exception ex){log+=ex.GetBaseException().Message+"\n";}
        }
        return Tuple.Create("?",log);
    }
}
