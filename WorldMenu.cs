using GeoScan.Core;
using System;
using System.IO;
using System.Windows.Forms;

partial class Radar {
 readonly RadarSession session=new RadarSession();
 Places places {get{return session.places;}}
 int generation {get{return session.generation;}}
 internal string SuspendedWorld {get{return session.SuspendedWorld;}}
 void Suspend(){
  session.Suspend(SetWorld);
  if(AlertChanged!=null)AlertChanged();
 }
 internal void Discontinuity(){Suspend();}
 internal void Resume(){
  if(SuspendedWorld==null)return;
  session.Resume(health.State==Health.Live&&health.Fresh,SetWorld);
  ReopenRoute();
  if(AlertChanged!=null)AlertChanged();
 }
 partial void ReopenRoute();
 partial void ChangeRoute();
 partial void StartHistory();
 partial void Recognize(System.Collections.Generic.List<string[]> rows);
 partial void MoveRoute(int[] pos,bool death);
 void ClearDestination(){session.ClearDestination();}
 void SetWorld(Places world){
  session.SetWorld(world,()=>ChangeRoute(),()=>StartHistory());
  away=showTrail=showDrops=showSites=false;
  drops=new Drops();arrival.Reset();chosen=null;Invalidate();
 }
 bool ReadDeath(string[] row){return session.ReadDeath(row);}
 void ChooseWorld(bool import){
  int token=generation;
  try{
   using(var f=new Form{Text="GeoScan · Perfil do mundo",Width=430,Height=220,
     StartPosition=FormStartPosition.CenterScreen,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false}){
    var box=new ComboBox{Left=16,Top=68,Width=380,Text=places==null?"":places.Name};
    box.Items.AddRange(Places.List(prefsDir));
    string legacy=Path.Combine(prefsDir,"ultima-morte.csv");
    int dim=0;
    if(import){
     var fields=File.ReadAllText(legacy).Trim().Split(',');
     if(fields.Length!=5||!int.TryParse(fields[4],out dim)||dim<0||dim>2)throw new InvalidDataException("Morte antiga inválida.");
    }
    var ok=new Button{Text=import?"Importar cópia":"Ativar perfil",Left=246,Top=116,Width=150,Height=34,DialogResult=DialogResult.OK};
    var cancel=new Button{Text="Cancelar",Left=16,Top=116,Width=110,Height=34,DialogResult=DialogResult.Cancel};
    f.Controls.AddRange(new Control[]{box,ok,cancel,new Label{Left=16,Top=15,Width=382,Height=49,
     Text=import?"Copiar morte antiga ("+new[]{"Mundo superior","Nether","End"}[dim]+"). Selecione ou digite o perfil de destino. O original será mantido.":"Confirme o mundo atual ou digite um novo nome. Ao trocar de mundo, selecione o perfil novamente. Pontos temporários serão descartados."}});
    f.AcceptButton=ok;f.CancelButton=cancel;
    if(f.ShowDialog()!=DialogResult.OK)return;
    var selected=new Places(prefsDir,box.Text,dim);
    if(import){selected.Import(legacy);MessageBox.Show("Cópia importada em "+selected.Name+". Ative o perfil para consultar.");return;}
    if(token!=generation||health.State!=Health.Live)throw new InvalidOperationException("A leitura mudou. Confirme novamente ao vivo.");
    selected.Create();SetWorld(selected);
   }
  }catch(Exception ex){MessageBox.Show(ex.Message,"GeoScan · Perfil");}
 }
 void AddWorldMenu(ContextMenuStrip menu){
  var item=new ToolStripMenuItem();
  item.DropDownItems.Add("Escolher ou criar perfil…",null,(o,e)=>ChooseWorld(false));
  item.DropDownItems.Add("Usar sessão temporária",null,(o,e)=>SetWorld(null));
  item.DropDownItems.Add("Importar morte antiga…",null,(o,e)=>ChooseWorld(true));
  menu.Items.Insert(0,item);
  var resume=new ToolStripMenuItem();
  resume.Click+=(o,e)=>{try{Resume();}catch(Exception ex){MessageBox.Show(ex.Message,"GeoScan · Perfil");}};
  menu.Items.Insert(1,resume);
  menu.Opening+=(o,e)=>{
   resume.Visible=SuspendedWorld!=null;resume.Text="Retomar mundo · "+SuspendedWorld;
   item.Text="Mundo · "+(places==null?"Temporário":places.Name);
   item.DropDownItems[0].Enabled=health.State==Health.Live;
   item.DropDownItems[2].Enabled=File.Exists(Path.Combine(prefsDir,"ultima-morte.csv"));
  };
 }
}
