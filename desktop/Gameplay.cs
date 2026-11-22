using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DungeonExplorer {
 public sealed partial class App {
  NativeSession session;
  WriteableBitmap gameBitmap;
  void InitializeGameplay(){
   Wire("Continue",delegate{StartGame();});Wire("EndGame",delegate{EndGame();if(MenuVisible)CloseMenu();});
   Get<TextBox>("MediaPath").TextChanged+=delegate{Button("Continue").IsEnabled=false;};
   Get<TextBox>("BiosPath").TextChanged+=delegate{Button("Continue").IsEnabled=false;};
  }
  void StartGame(){
   if(session!=null)return;
   try{
    session=new NativeSession(game,Get<TextBox>("MediaPath").Text.Trim(),Get<TextBox>("BiosPath").Text.Trim(),window.Dispatcher,PresentGame,GameStopped);
    Get<ScrollViewer>("BodyScroll").Visibility=Visibility.Collapsed;Get<Grid>("Gameplay").Visibility=Visibility.Visible;
    Button("EndGame").Visibility=Visibility.Visible;Text("Footer").Text=(game==2?"DUNGEON EXPLORER II":"DUNGEON EXPLORER")+" · EXECUÇÃO NATIVA EXPERIMENTAL · ENTER = RUN · ESC = MENU";
    Get<Grid>("Gameplay").Focus();session.Start();
   }catch(Exception error){if(session!=null){session.Dispose();session=null;}Text("ReadStatus").Text="Não foi possível iniciar";Text("ReadDetail").Text=error.Message;}
  }
  void PresentGame(byte[] pixels,int width,int height){
   if(session==null||closing)return;
   if(gameBitmap==null||gameBitmap.PixelWidth!=width||gameBitmap.PixelHeight!=height){gameBitmap=new WriteableBitmap(width,height,96,96,PixelFormats.Bgra32,null);Get<Image>("GameFrame").Source=gameBitmap;}
   gameBitmap.WritePixels(new Int32Rect(0,0,width,height),pixels,width*4,0);
  }
  void EndGame(){
   if(session!=null){session.Dispose();session=null;}
   Get<Grid>("Gameplay").Visibility=Visibility.Collapsed;Get<ScrollViewer>("BodyScroll").Visibility=Visibility.Visible;
   Button("EndGame").Visibility=Visibility.Collapsed;Get<Image>("GameFrame").Source=null;gameBitmap=null;
   Text("Footer").Text="ARQUIVOS ORIGINAIS · EXECUÇÃO NATIVA EM DESENVOLVIMENTO";
  }
  void GameStopped(string message){
   EndGame();Text("ReadStatus").Text="A execução nativa foi interrompida";Text("ReadDetail").Text="Esta versão experimental encontrou uma função ainda não suportada. Os detalhes foram registrados no log.";
   Get<TextBox>("Log").AppendText(Environment.NewLine+"RUNTIME  "+message+Environment.NewLine);
   try{string path=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"local/user/native-error.log");Directory.CreateDirectory(Path.GetDirectoryName(path));File.AppendAllText(path,DateTime.Now.ToString("O")+" "+message+Environment.NewLine);}catch(IOException){}
  }
  void UpdateGameInput(List<Platform.Pad> pads){
   if(session==null)return;
   var masks=new byte[5];
   if(window.IsActive&&!MenuVisible){
    string[] actions={"I","II","Select","Run","Up","Right","Down","Left"};
    for(int player=0;player<5;player++){
     InputProfile profile;string key="game:"+game+"/player:"+(player+1);
     if(prefs.Profiles==null||!prefs.Profiles.TryGetValue(key,out profile)||profile==null){if(player!=0)continue;profile=InputProfile.Create();}
     var keys=new HashSet<string>();
     foreach(string token in profile.Keyboard.Values){Key parsed;if(token!=null&&token.StartsWith("key:")&&Enum.TryParse<Key>(token.Substring(4),out parsed)&&parsed!=Key.None&&Keyboard.IsKeyDown(parsed))keys.Add(token);}
     var pad=pads.FirstOrDefault(p=>p.DeviceKey==profile.DeviceKey);
     var live=profile.Resolve(keys,pad==null?new HashSet<string>():pad.Inputs);
     for(int bit=0;bit<actions.Length;bit++)if(live.Contains(actions[bit]))masks[player]|=(byte)(1<<bit);
    }
   }
   session.SetInput(masks);
  }
 }
}
