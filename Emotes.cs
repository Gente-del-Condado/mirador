using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

// Los índices IRC cuentan puntos de código, no unidades UTF-16.
static class Emotes {
    public static Dictionary<string,string> Codigos(Mensaje m){
        var res=new Dictionary<string,string>();
        if(String.IsNullOrEmpty(m.Emotes))return res;
        var puntos=new List<int>();
        for(int i=0;i<m.Texto.Length;i++)if(!Char.IsLowSurrogate(m.Texto[i]))puntos.Add(i);
        puntos.Add(m.Texto.Length);
        foreach(var grupo in m.Emotes.Split('/')){
            var match=Regex.Match(grupo,@"^([a-zA-Z0-9_-]{1,100}):(\d{1,4})-(\d{1,4})");
            if(!match.Success)continue;
            int a=int.Parse(match.Groups[2].Value),b=int.Parse(match.Groups[3].Value)+1;
            if(a>=b||b>=puntos.Count)continue;
            string codigo=m.Texto.Substring(puntos[a],puntos[b]-puntos[a]);
            if(!codigo.Contains(" "))res[codigo]=match.Groups[1].Value;
        }
        return res;
    }
    static readonly HttpClient http=new HttpClient{Timeout=TimeSpan.FromSeconds(6),MaxResponseContentBufferSize=262144};
    static readonly SemaphoreSlim cupo=new SemaphoreSlim(4);
    public static async Task<byte[]> Descargar(string id){
        await cupo.WaitAsync().ConfigureAwait(false);
        try{
            var b=await http.GetByteArrayAsync("https://static-cdn.jtvnw.net/emoticons/v2/"+id+"/static/dark/1.0").ConfigureAwait(false);
            return b.Length>8 && b[0]==137 && b[1]==80?b:null;
        }catch(Exception){return null;}finally{cupo.Release();}
    }
}
