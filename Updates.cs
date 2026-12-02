using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BlockPilot {
public class ReleaseInfo { public string version {get;set;} public string sha256 {get;set;} public string url {get;set;} public long size {get;set;} }
public class PilotSettings {
    public bool automaticDownloads {get;set;}
    public string goal {get;set;} public string model {get;set;}
    public int steps {get;set;} public bool autoPlan {get;set;}
    public int imageDetail {get;set;} public bool extendedBudgets {get;set;}
    public bool motionCommands {get;set;} public string plannerModel {get;set;}
    public int pixelsPer90 {get;set;} public int millisecondsPerBlock {get;set;}
    public bool efficientControl {get;set;} public string walkCalibrationAt {get;set;}
    public PilotSettings(){automaticDownloads=true;steps=500;motionCommands=true;pixelsPer90=180;millisecondsPerBlock=250;efficientControl=true;}
    public static string PathName {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"BlockPilot-settings.json");}}
    public static PilotSettings Load(){try{return Ollama.Json().Deserialize<PilotSettings>(File.ReadAllText(PathName))??new PilotSettings();}catch{return new PilotSettings();}}
    public void UpgradeBudgets(){if(!extendedBudgets){steps=500;extendedBudgets=true;}}
    public void Save(){File.WriteAllText(PathName,Ollama.Json().Serialize(this));}
}
public sealed class Updater : IDisposable {
    public const string CurrentVersion="1.8";
    public const string SourceRoot="https://raw.githubusercontent.com/AdamDoesCode2/BlockPilot/main/";
    public const string ManifestUrl=SourceRoot+"updates/latest.json";
    readonly HttpClient http;
    public Updater(HttpMessageHandler handler=null){
        ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
        http=new HttpClient(handler??new HttpClientHandler{AllowAutoRedirect=false});
        http.Timeout=TimeSpan.FromMinutes(2);http.DefaultRequestHeaders.UserAgent.ParseAdd("BlockPilot/"+CurrentVersion);
        http.DefaultRequestHeaders.CacheControl=new System.Net.Http.Headers.CacheControlHeaderValue{NoCache=true};
    }
    public static Version VersionOf(string value){
        if(value==null || !Regex.IsMatch(value,@"\A\d{1,5}\.\d{1,5}(\.\d{1,5})?(\.\d{1,5})?\z"))throw new Exception("Invalid release version.");
        var v=new Version(value);return new Version(v.Major,v.Minor,Math.Max(v.Build,0),Math.Max(v.Revision,0));
    }
    public static void Validate(ReleaseInfo r){
        if(r==null)throw new Exception("Empty update manifest.");VersionOf(r.version);
        if(r.sha256==null || !Regex.IsMatch(r.sha256,@"\A[0-9a-fA-F]{64}\z"))throw new Exception("Invalid release checksum.");
        string expected=SourceRoot+"releases/"+r.version+"/BlockPilot.exe";
        if(r.url!=expected)throw new Exception("Update URL is not the pinned BlockPilot repository release path.");
        if(r.size<1024 || r.size>32*1024*1024)throw new Exception("Update size is outside the permitted limit.");
    }
    public static string Hash(string path){using(var sha=SHA256.Create())using(var f=File.OpenRead(path)){return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","").ToLowerInvariant();}}
    public static void Verify(string path,ReleaseInfo r){Validate(r);if(new FileInfo(path).Length!=r.size || Hash(path)!=r.sha256.ToLowerInvariant())throw new Exception("Update checksum or size did not match. Existing app is unchanged.");using(var f=File.OpenRead(path)){if(f.ReadByte()!=77||f.ReadByte()!=90)throw new Exception("Update is not a Windows executable.");}}
    public async Task<ReleaseInfo> Check(CancellationToken token){
        using(var response=await http.GetAsync(ManifestUrl,HttpCompletionOption.ResponseHeadersRead,token)){
            if(response.StatusCode==HttpStatusCode.NotFound)throw new Exception("Update source is not published yet. Current app remains usable.");
            response.EnsureSuccessStatusCode();
            if(response.Content.Headers.ContentLength>8192)throw new Exception("Update manifest is too large.");
            using(var stream=await response.Content.ReadAsStreamAsync())using(var memory=new MemoryStream()){
                var buffer=new byte[1024];int n;
                while((n=await stream.ReadAsync(buffer,0,buffer.Length,token))>0){if(memory.Length+n>8192)throw new Exception("Update manifest is too large.");memory.Write(buffer,0,n);}
                var r=Ollama.Json().Deserialize<ReleaseInfo>(System.Text.Encoding.UTF8.GetString(memory.ToArray()));Validate(r);return r;
            }
        }
    }
    public async Task<string> Download(ReleaseInfo r,string root,CancellationToken token){
        Validate(r);if(VersionOf(r.version)<=VersionOf(CurrentVersion))throw new Exception("Update is not newer than this version.");
        string dir=Path.Combine(root,".updates");Directory.CreateDirectory(dir);
        string ready=Path.Combine(dir,"BlockPilot-"+r.version+".exe"),partial=ready+".part";
        if(File.Exists(ready)){try{Verify(ready,r);return ready;}catch{}}
        try{
            using(var response=await http.GetAsync(r.url,HttpCompletionOption.ResponseHeadersRead,token)){
                response.EnsureSuccessStatusCode();
                if(response.Content.Headers.ContentLength.HasValue && response.Content.Headers.ContentLength.Value!=r.size)throw new Exception("Download size differs from release manifest.");
                using(var input=await response.Content.ReadAsStreamAsync())using(var output=new FileStream(partial,FileMode.Create,FileAccess.Write,FileShare.None)){
                    byte[] buffer=new byte[16384];int n;long total=0;
                    while((n=await input.ReadAsync(buffer,0,buffer.Length,token))>0){total+=n;if(total>r.size)throw new Exception("Update exceeds expected size.");await output.WriteAsync(buffer,0,n,token);}
                }
            }
            Verify(partial,r);File.Copy(partial,ready,true);File.Delete(partial);
            File.WriteAllText(Path.Combine(dir,"pending.json"),Ollama.Json().Serialize(r));return ready;
        }catch{if(File.Exists(partial))File.Delete(partial);throw;}
    }
    public static void BeginApply(ReleaseInfo release){
        Validate(release);string root=AppDomain.CurrentDomain.BaseDirectory,dir=Path.Combine(root,".updates");
        string staged=Path.Combine(dir,"BlockPilot-"+release.version+".exe");Verify(staged,release);
        string helper=Path.Combine(dir,"BlockPilot.UpdateHelper.exe");File.Copy(Application.ExecutablePath,helper,true);
        Process.Start(new ProcessStartInfo(helper,"--apply-update "+Process.GetCurrentProcess().Id+" "+release.version+" "+release.sha256+" "+release.size){UseShellExecute=false,CreateNoWindow=true});
    }
    public static void ReplaceInstalled(string root,string staged,ReleaseInfo r){
        Verify(staged,r);string target=Path.Combine(root,"BlockPilot.exe"),backup=Path.Combine(root,"BlockPilot.previous.exe"),next=Path.Combine(root,"BlockPilot.next.exe");
        File.Copy(staged,next,true);File.Replace(next,target,backup);
    }
    public static void Apply(string[] args){
        try{
            if(args.Length!=5)throw new Exception("Invalid update arguments.");
            string dir=AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            if(Path.GetFileName(dir)!=".updates" || Path.GetFileName(Application.ExecutablePath)!="BlockPilot.UpdateHelper.exe")throw new Exception("Updater is not in the expected installation folder.");
            string root=Directory.GetParent(dir).FullName;
            var r=new ReleaseInfo{version=args[2],sha256=args[3],size=Int64.Parse(args[4]),url=SourceRoot+"releases/"+args[2]+"/BlockPilot.exe"};Validate(r);
            if(VersionOf(r.version)<=VersionOf(CurrentVersion))throw new Exception("Refusing an older or equal version.");
            int parent=Int32.Parse(args[1]);
            try{using(var p=Process.GetProcessById(parent)){if(!p.WaitForExit(45000))throw new Exception("BlockPilot did not close. Update not applied.");}}catch(ArgumentException){}
            string staged=Path.Combine(dir,"BlockPilot-"+r.version+".exe"),target=Path.Combine(root,"BlockPilot.exe"),backup=Path.Combine(root,"BlockPilot.previous.exe"),next=Path.Combine(root,"BlockPilot.next.exe");
            ReplaceInstalled(root,staged,r);
            try{Process.Start(new ProcessStartInfo(target){WorkingDirectory=root,UseShellExecute=true});}
            catch{File.Copy(backup,next,true);File.Replace(next,target,null);throw;}
        }catch(Exception e){MessageBox.Show("Update could not be completed: "+e.Message+"\nYour previous version is retained when replacement has not succeeded, or in BlockPilot.previous.exe after replacement.","BlockPilot updater");}
    }
    public static string InstallShortcut(){
        string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BlockPilot");Directory.CreateDirectory(root);
        string target=Path.Combine(root,"BlockPilot.exe");
        if(!String.Equals(Path.GetFullPath(Application.ExecutablePath),Path.GetFullPath(target),StringComparison.OrdinalIgnoreCase)){
            File.Copy(Application.ExecutablePath,target,true);
            foreach(string name in new[]{"BlockPilot-settings.json","BlockPilot-diagnostics.txt"}){
                string from=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,name),to=Path.Combine(root,name);if(File.Exists(from)&&!File.Exists(to))File.Copy(from,to);
            }
        }
        string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"BlockPilot.lnk");
        CreateShortcut(target,root,link);return target;
    }
    public static bool IsInstalled {get{return String.Equals(Path.GetFullPath(Application.ExecutablePath),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"BlockPilot","BlockPilot.exe"),StringComparison.OrdinalIgnoreCase);}}
    public static string CreateShortcut(string target,string root,string link){
        Type type=Type.GetTypeFromProgID("WScript.Shell");object shell=null,shortcut=null;
        try{
            shell=Activator.CreateInstance(type);shortcut=type.InvokeMember("CreateShortcut",BindingFlags.InvokeMethod,null,shell,new object[]{link});
            Type st=shortcut.GetType();st.InvokeMember("TargetPath",BindingFlags.SetProperty,null,shortcut,new object[]{target});st.InvokeMember("WorkingDirectory",BindingFlags.SetProperty,null,shortcut,new object[]{root});
            st.InvokeMember("Description",BindingFlags.SetProperty,null,shortcut,new object[]{"BlockPilot local Minecraft controller"});st.InvokeMember("Save",BindingFlags.InvokeMethod,null,shortcut,null);
            if(!File.Exists(link))throw new IOException("Windows did not create the desktop shortcut file. Use File Explorer to create it manually; the installed app is unchanged.");
            return (string)st.InvokeMember("TargetPath",BindingFlags.GetProperty,null,shortcut,null);
        }finally{if(shortcut!=null)System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shortcut);if(shell!=null)System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);}
    }
    public void Dispose(){http.Dispose();}
}
}










