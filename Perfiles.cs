using System;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Mirador {
    const int TotalPerfiles=5;
    int perfil;
    readonly ToolStripMenuItem[] opciones=new ToolStripMenuItem[TotalPerfiles+1];
    static readonly string[] visuales={"X","Y","Tamano","Color","Chat","ChatX","ChatY","ChatPx","ChatTiempo","ChatFondo","ChatW","ChatH","IntervaloSegundos","ObsFuente"};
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
    void AtajosPerfiles(){
        for(int i=1;i<=TotalPerfiles;i++)
            opciones[i].ShortcutKeyDisplayString=RegisterHotKey(Handle,10+i,0x4006,(uint)Keys.D0+(uint)i)?"Ctrl+Mayús+"+i:"Atajo ocupado";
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
        Location=new Point((int)cfg.GetValue("X",32),(int)cfg.GetValue("Y",72));
        pixels=(int)cfg.GetValue("Tamano",36);
        tinta=Color.FromArgb((int)cfg.GetValue("Color",Color.White.ToArgb()));
        if(fuente!=(string)cfg.GetValue("ObsFuente",""))IniciarObs();
        int periodo=(int)cfg.GetValue("IntervaloSegundos",Predeterminado)*1000;
        if(intervaloMs!=periodo){intervaloMs=periodo;if(canal!="")Actualizar();}
        if((chat!=null)!=((int)cfg.GetValue("Chat",0)!=0))ArrancarChat();
        else if(chat!=null)chat.LeerPerfil(cfg);
        RefrescarPerfiles();Pintar();RevisarCapas();
    }
}
