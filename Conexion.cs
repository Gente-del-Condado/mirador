using System;
using System.Drawing;
using System.Windows.Forms;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Microsoft.Win32;

partial class Mirador {
    const string Clave=@"Software\MiradorTwitch";
    static string CargarSesion(){
        using(var k=Registry.CurrentUser.OpenSubKey(Clave)){
            var b=k==null?null:k.GetValue("Sesion") as byte[];
            if(b!=null)try{return Encoding.UTF8.GetString(ProtectedData.Unprotect(b,null,DataProtectionScope.CurrentUser));}
            catch(CryptographicException){}
            return "";
        }
    }
    static void GuardarSesion(string datos){
        using(var k=Registry.CurrentUser.CreateSubKey(Clave)){
            if(datos=="")k.DeleteValue("Sesion",false);
            else k.SetValue("Sesion",ProtectedData.Protect(Encoding.UTF8.GetBytes(datos),null,DataProtectionScope.CurrentUser),RegistryValueKind.Binary);
        }
    }
    readonly Twitch twitch=new Twitch(CargarSesion(),GuardarSesion);
    readonly System.Windows.Forms.Timer mantenimiento=new System.Windows.Forms.Timer{Interval=60000};
    Form conexion;
    void Conectar(){
        if(conexion!=null){conexion.Activate();return;}
        var f=conexion=new Form{Text="Mirador 1.6.1   ·   Conexión con Twitch",Font=new Font("Segoe UI",10),
            StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,
            MaximizeBox=false,MinimizeBox=false,TopMost=true,Icon=tray.Icon,ClientSize=new Size(460,400),
            BackColor=Color.FromArgb(26,24,36),ForeColor=Color.White};
        f.Controls.Add(new Label{Text="1. Registra la aplicación una sola vez",Left=20,Top=16,AutoSize=true,Font=new Font("Segoe UI",12,FontStyle.Bold)});
        f.Controls.Add(new Label{Text="Elige un nombre único, por ejemplo MiradorMiCanal.\nTipo de cliente público (Public). Si pide URL de redirección,\nañade https://localhost:3000",Left=20,Top=54,Width=425,Height=68});
        var web=new Button{Text="Abrir consola de Twitch ↗",Left=20,Top=125,Width=420,Height=35,FlatStyle=FlatStyle.Flat};
        web.Click+=(s,e)=>{try{System.Diagnostics.Process.Start("https://dev.twitch.tv/console/apps");}catch{MessageBox.Show(f,"Abre https://dev.twitch.tv/console/apps");}};
        f.Controls.Add(web);
        f.Controls.Add(new Label{Text="2. Pega el Client ID público",Left=20,Top=177,AutoSize=true,Font=new Font("Segoe UI",12,FontStyle.Bold)});
        var client=new TextBox{Left=20,Top=214,Width=420,Text=twitch.Cliente??(string)cfg.GetValue("ClientId","")};
        var info=new Label{Left=20,Top=257,Width=420,Height=65,Text=twitch.Conectado?"Sesión guardada. Puedes cerrar esta ventana.":"Pulsa Conectar y autoriza Mirador en twitch.tv.\nNo pegues tu contraseña ni un secreto de cliente."};
        var login=new Button{Text="Conectar con Twitch",Left=20,Top=335,Width=253,Height=42,FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(108,65,215)};
        var salir=new Button{Text="Olvidar sesión",Left=285,Top=335,Width=155,Height=42,FlatStyle=FlatStyle.Flat,Enabled=twitch.Conectado};
        f.Controls.AddRange(new Control[]{client,info,login,salir});
        var cancelar=new CancellationTokenSource();
        login.Click+=async(s,e)=>{
            string id=client.Text.Trim();
            if(!System.Text.RegularExpressions.Regex.IsMatch(id,"^[a-zA-Z0-9]{10,64}$")){info.Text="Comprueba el Client ID de la consola de Twitch.";return;}
            login.Enabled=salir.Enabled=client.Enabled=false;
            info.Text="Solicitando autorización…";
            try{
                await twitch.Conectar(id,(uri,codigo)=>{
                    info.Text="Autoriza en twitch.tv/activate con el código "+codigo+".\nMantén esta ventana abierta mientras autorizas.";
                    try{System.Diagnostics.Process.Start(uri.AbsoluteUri);}catch{}
                },cancelar.Token);
                if(f.IsDisposed)return;
                cfg.SetValue("ClientId",id);
                info.Text="Twitch conectado. Ya puedes cerrar esta ventana.";
                if(canal!="")Actualizar();
            }catch(Exception ex){
                if(!f.IsDisposed)info.Text=ex is InvalidOperationException?ex.Message:"No se pudo conectar. Comprueba tu conexión y el Client ID.";
            }finally{if(!f.IsDisposed){login.Enabled=client.Enabled=true;salir.Enabled=twitch.Conectado;}}
        };
        salir.Click+=async(s,e)=>{
            login.Enabled=salir.Enabled=false;
            try{
                await twitch.Olvidar();
                if(f.IsDisposed)return;
                info.Text="Sesión eliminada de este PC. Se usarán DecAPI e IVR.";
                if(canal!="")Actualizar();
            }catch{if(!f.IsDisposed)info.Text="No se pudo borrar la sesión.";}
            finally{if(!f.IsDisposed){login.Enabled=true;salir.Enabled=twitch.Conectado;}}
        };
        f.FormClosed+=(s,e)=>{cancelar.Cancel();conexion=null;};
        f.AutoScaleDimensions=new SizeF(96,96);f.AutoScaleMode=AutoScaleMode.Dpi;
        f.Show();
    }
}
