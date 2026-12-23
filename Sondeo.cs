using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

static class Sondeo {
    public static async Task Ejecutar(int intervalo, CancellationToken token,
        Func<CancellationToken,Task<Tuple<string,string>>> consultar,
        Action<DateTime,Tuple<string,string>> publicar) {
        try {
            while(!token.IsCancellationRequested) {
                var reloj=Stopwatch.StartNew();
                DateTime inicio=DateTime.Now;
                Tuple<string,string> lectura;
                try { lectura=await consultar(token).ConfigureAwait(false); }
                catch(Exception ex) { lectura=Tuple.Create("?",ex.GetBaseException().Message); }
                if(token.IsCancellationRequested)return;
                publicar(inicio,lectura);
                long espera=intervalo-reloj.ElapsedMilliseconds;
                if(espera>0)await Task.Delay((int)espera,token).ConfigureAwait(false);
            }
        } catch(OperationCanceledException) { if(!token.IsCancellationRequested)throw; }
    }
}
