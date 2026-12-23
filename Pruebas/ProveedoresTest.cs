using System;
using System.Threading;
using System.Threading.Tasks;
class ProveedoresTest {
    static void Main(){
        var c=new Proveedores(CancellationToken.None);
        Task.WaitAll(c.Cargar(""),c.Cargar("71092938"));
        var m=new Mensaje{Texto="xqcSlam SteerR SourPls ZrehplaR gachiGASM peepoClap WideHard",Emotes="emotesv2_3a5b59f49ec2433bb76a0071ec4997bb:0-6",Catalogos=c};
        int total=0;
        foreach(var p in Emotes.Partes(m)){
            if(p.id==null){if(p.texto.Trim()!="")Console.WriteLine("Sin código "+p.texto);continue;}
            var bytes=Emotes.Descargar(p.id).Result;
            Console.WriteLine(p.texto+" "+p.id+" "+(bytes==null?"sin imagen":bytes.Length+" bytes"));
            if(bytes!=null)total++;
        }
        var ffz=new Proveedores(CancellationToken.None);
        ffz.Cargar("195261109").Wait();
        var animado=ffz.Buscar("majSKATE");
        Console.WriteLine("FFZ animado "+animado);
        if(animado==null||!animado.StartsWith("ffzgif:")||Emotes.Descargar(animado).Result==null)throw new Exception("FFZ animado");
        if(total!=7)throw new Exception("Revisar catálogos y conectividad");
    }
}
