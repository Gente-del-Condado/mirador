using System;
using System.Text;
static class Versiones {
    public static void Probar(){
        if(Servicios.Nueva("v"+Servicios.VersionActual)||Servicios.Nueva("v1.0")||
            Servicios.Nueva("v999.0-rc.1")||Servicios.Nueva("v999.0/otro")||
            !Servicios.Nueva("v999.0"))throw new Exception("Comparación de versiones");
        var b=Encoding.UTF8.GetBytes("abc");
        const string sumas="ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad  paquete.zip\n";
        if(!Servicios.Verificar(b,"paquete.zip",sumas)||Servicios.Verificar(b,"otro.zip",sumas)||
            Servicios.Verificar(new byte[]{1,2},"paquete.zip",sumas))throw new Exception("Verificación de paquetes");
        Mensaje visto=null;
        Chat.Procesar("@reply-parent-display-name=Luna;emotes=25:0-4 :test!a PRIVMSG #prueba :Kappa","prueba",(a,m)=>visto=m);
        if(visto.Respuesta!="Luna"||Emotes.Partes(visto)[0].id!="25")throw new Exception("Respuesta");
        Console.WriteLine("OK versiones, sumas y respuestas con emotes");
    }
}
