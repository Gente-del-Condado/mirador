using System.Linq;
using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Mirador {
    const int TotalPerfiles=5;
    int perfil;
    readonly ToolStripMenuItem[] opciones=new ToolStripMenuItem[TotalPerfiles+1];
    static readonly string[] visuales=new string[]{"X","Y","Tamano","Color","Chat","ChatX","ChatY","ChatPx","ChatTiempo","ChatFondo","ChatW","ChatH","IntervaloSegundos","ObsFuente"}.Concat(Esquema().Select(a=>a[1])).ToArray();
    RegistryKey Perfil(int n){return cfg.CreateSubKey(@"Perfiles\"+n);}
    string NombrePerfil(int n){
        using(var p=Perfil(n))return (string)p.GetValue("Nombre","Perfil "+n);
    }
    void GuardarPerfil(){
        using(var p=Perfil(perfil)){
            foreach(string k in visuales){
                object valor=cfg.GetValue(k);
                if(valor==null)p.DeleteValue(k,false);else p.SetValue(k,valor);
            }
            p.SetValue("Guardado",1);
        }
    }
    void MenuPerfiles(ContextMenuStrip menu){
        perfil=Math.Max(1,Math.Min(TotalPerfiles,(int)cfg.GetValue("Perfil",1)));
        var grupo=new ToolStripMenuItem("Perfiles");
        menu.Items.Add(grupo);
        for(int i=1;i<=TotalPerfiles;i++){
            int n=i;
            opciones[i]=new ToolStripMenuItem();
            opciones[i].Click+=(s,e)=>CambiarPerfil(n);
            grupo.DropDownItems.Add(opciones[i]);
        }
        grupo.DropDownItems.Add("Configurar atajos…",null,(s,e)=>EditarAtajos());
        grupo.DropDownItems.Add("Renombrar el actual…",null,(s,e)=>Renombrar());
        grupo.DropDownItems.Add("Los nuevos copian el perfil activo").Enabled=false;
        RefrescarPerfiles();
    }
    void RefrescarPerfiles(){
        for(int i=1;i<=TotalPerfiles;i++){
            opciones[i].Text=i+" · "+NombrePerfil(i).Replace("&","&&");
            opciones[i].Checked=perfil==i;
        }
        tray.Text="Mirador · "+perfil+" · "+NombrePerfil(perfil);
    }
    readonly Keys[] teclas=new Keys[6];
    static Keys Inicial(int n){return Keys.Control|Keys.Shift|(Keys)((int)Keys.D0+n);}
    static string Etiqueta(Keys k){
        if(k==Keys.None)return "Sin atajo";
        return ((k&Keys.Control)!=0?"Ctrl + ":"")+((k&Keys.Alt)!=0?"Alt + ":"")+
               ((k&Keys.Shift)!=0?"Mayús + ":"")+new KeysConverter().ConvertToString(k&Keys.KeyCode);
    }
    void Liberar(){
        for(int i=1;i<=5;i++)UnregisterHotKey(Handle,10+i);
    }
    int Registrar(Keys[] lista){
        int error=0;
        for(int i=1;i<=5;i++){
            Keys k=lista[i];
            uint mods=0x4000u|((k&Keys.Control)!=0?2u:0u)|((k&Keys.Shift)!=0?4u:0u)|((k&Keys.Alt)!=0?1u:0u);
            bool ok=k==Keys.None || RegisterHotKey(Handle,10+i,mods,(uint)(k&Keys.KeyCode));
            opciones[i].ShortcutKeyDisplayString=ok?Etiqueta(k):"Atajo ocupado";
            if(!ok)error=i;
        }
        return error;
    }
    void AtajosPerfiles(){
        for(int i=1;i<=5;i++)teclas[i]=(Keys)(int)cfg.GetValue("Atajo"+i,(int)Inicial(i));
        Registrar(teclas);
    }
    string GuardarAtajos(Keys[] lista){
        for(int i=1;i<=5;i++)for(int j=1;j<i;j++)
            if(lista[i]!=Keys.None && lista[i]==lista[j])return "Los perfiles "+j+" y "+i+" usan el mismo atajo.";
        Liberar();
        int fallo=Registrar(lista);
        if(fallo!=0){
            Liberar();Registrar(teclas);
            return "Atajo ocupado en el perfil "+fallo+". Elige otro.";
        }
        for(int i=1;i<=5;i++)cfg.SetValue("Atajo"+i,(int)(teclas[i]=lista[i]));
        return "";
    }
    void EditarAtajos(){
        using(var f=new Form{Text="Mirador · Atajos de perfiles",TopMost=true,StartPosition=FormStartPosition.CenterScreen,
            ClientSize=new Size(504,343),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,Font=new Font("Segoe UI",10)}){
            var lista=(Keys[])teclas.Clone();
            var campos=new TextBox[6];
            var aviso=new Label{Left=18,Top=244,Width=469,Height=44,ForeColor=Color.DarkRed};
            f.Controls.Add(aviso);
            f.Controls.Add(new Label{Left=18,Top=14,Width=475,Height=33,Text="Pulsa una combinación en cada campo. Supr quita el atajo."});
            for(int i=1;i<=5;i++){
                int n=i;
                int y=50+38*(i-1);
                f.Controls.Add(new Label{Left=18,Top=y+3,Width=218,AutoEllipsis=true,UseMnemonic=false,Text=n+" · "+NombrePerfil(n)});
                var t=campos[i]=new TextBox{ReadOnly=true,Left=240,Top=y,Width=242,Text=Etiqueta(lista[n])};
                t.KeyDown+=(s,e)=>{
                    if(e.KeyCode==Keys.Tab||e.KeyCode==Keys.Escape)return;
                    e.SuppressKeyPress=true;
                    int k=(int)e.KeyCode;
                    if(k==16||k==17||k==18)return;
                    if(e.KeyData==Keys.Delete)lista[n]=Keys.None;
                    else if((k>=112 && k<=135 && k!=123) || (e.Modifiers!=Keys.None && ((k>=48 && k<=57)||(k>=65 && k<=90)||(k>=96 && k<=105))))lista[n]=e.KeyData;
                    else{aviso.Text="Usa Ctrl, Alt o Mayús con una letra o número, o una tecla F excepto F12.";return;}
                    t.Text=Etiqueta(lista[n]);aviso.Text="";
                };
                f.Controls.Add(t);
            }
            var reset=new Button{Text="Restablecer",Left=18,Top=291,Width=132,Height=36};
            var save=new Button{Text="Guardar",Left=256,Top=291,Width=110,Height=36};
            var cancel=new Button{Text="Cancelar",Left=372,Top=291,Width=110,Height=36,DialogResult=DialogResult.Cancel};
            reset.Click+=(s,e)=>{for(int j=1;j<=5;j++)campos[j].Text=Etiqueta(lista[j]=Inicial(j));aviso.Text="";};
            save.Click+=(s,e)=>{aviso.Text=GuardarAtajos(lista);if(aviso.Text=="")f.DialogResult=DialogResult.OK;else Liberar();};
            f.Controls.AddRange(new Control[]{reset,save,cancel});f.CancelButton=cancel;
            f.AutoScaleDimensions=new SizeF(96,96);f.AutoScaleMode=AutoScaleMode.Dpi;
            nombrando=true;Liberar();
            try{f.ShowDialog();}finally{nombrando=false;if(f.DialogResult!=DialogResult.OK)Registrar(teclas);}
        }
    }
    bool nombrando;
    void Renombrar(){
        using(var f=new Form{Text="Mirador · Nombre del perfil "+perfil,TopMost=true,StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(320,92),FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
            var t=new TextBox{Left=12,Top=14,Width=296,MaxLength=32,Text=NombrePerfil(perfil)};
            var b=new Button{Text="Guardar",Left=208,Top=49,Width=100,Height=30,DialogResult=DialogResult.OK};
            f.Controls.Add(t);f.Controls.Add(b);f.AcceptButton=b;
            nombrando=true;
            try{
                if(f.ShowDialog()==DialogResult.OK && t.Text.Trim()!=""){
                    using(var p=Perfil(perfil))p.SetValue("Nombre",t.Text.Trim());
                    RefrescarPerfiles();
                }
            }finally{nombrando=false;}
        }
    }
    void CambiarPerfil(int n){
        if(n==perfil || nombrando)return;
        if(ajustes!=null || ajustesChat!=null || ajustesObs!=null){
            tray.ShowBalloonTip(2000,"Mirador","Cierra los ajustes antes de cambiar de perfil.",ToolTipIcon.Info);return;
        }
        GuardarPerfil();
        using(var p=Perfil(n)){
            if(p.GetValue("Guardado")!=null)foreach(string k in visuales){
                object v=p.GetValue(k);
                if(v==null)cfg.DeleteValue(k,false);else cfg.SetValue(k,v);
            }
        }
        cfg.SetValue("Perfil",perfil=n);
        GuardarPerfil();
        AplicarPerfil();
    }
    void AplicarPerfil(){
        LeerEstilo();
        Location=new Point((int)cfg.GetValue("X",32),(int)cfg.GetValue("Y",72));
        pixels=(int)cfg.GetValue("Tamano",36);
        tinta=Color.FromArgb((int)cfg.GetValue("Color",Color.White.ToArgb()));
        if(extrasObs!=Extras()||fuente!=(string)cfg.GetValue("ObsFuente",""))IniciarObs();
        int periodo=(int)cfg.GetValue("IntervaloSegundos",Predeterminado)*1000;
        if(intervaloMs!=periodo){intervaloMs=periodo;if(canal!="")Actualizar();}
        if((chat!=null)!=((int)cfg.GetValue("Chat",0)!=0))ArrancarChat();
        else if(chat!=null)chat.LeerPerfil(cfg);
        RefrescarPerfiles();Pintar();RevisarCapas();
    }
}
