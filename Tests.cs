using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using BlockPilot;
public class FakeControls : IControls {
    public bool focused=true, emergency=false, loseFocusOnDown=false, failOnDown=false, loseFocusOnMove=false;
    public int totalX,totalY;
    public List<string> events=new List<string>();
    public bool Focused{get{return focused;}}public bool Emergency{get{return emergency;}}
    public void Key(int scan,bool down){events.Add("key:"+scan+":"+down);if(down&&loseFocusOnDown)focused=false;if(down&&failOnDown)throw new Exception("input failed");}
    public void Mouse(uint flags,int x,int y){events.Add("mouse:"+flags);totalX+=x;totalY+=y;if((flags==2||flags==8)&&loseFocusOnDown)focused=false;if((flags&1)!=0&&loseFocusOnMove)focused=false;}
}
public class FakeHttp : HttpMessageHandler {
    public string response, request; public Uri uri;
    public FakeHttp(string r){response=r;}
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken t){uri=r.RequestUri;request=r.Content==null?null:await r.Content.ReadAsStringAsync();return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(response)};}
}
public class UpdateHttp : HttpMessageHandler {
    public byte[] bytes;public HttpStatusCode status=HttpStatusCode.OK;
    public UpdateHttp(byte[] data){bytes=data;}
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r,CancellationToken t){return Task.FromResult(new HttpResponseMessage(status){Content=new ByteArrayContent(bytes)});}
}
public static class Tests {
    static IEnumerable<System.Windows.Forms.Control> All(System.Windows.Forms.Control parent){foreach(System.Windows.Forms.Control c in parent.Controls){yield return c;foreach(var child in All(c))yield return child;}}
    static void CheckUpdateUi(bool failure){
        string manifest=Ollama.Json().Serialize(new ReleaseInfo{version=Updater.CurrentVersion,size=2048,sha256=new string('0',64),url=Updater.SourceRoot+"releases/"+Updater.CurrentVersion+"/BlockPilot.exe"});
        using(var form=new PilotForm(new FakeHttp(failure?"invalid JSON":manifest))){
            form.Show();System.Windows.Forms.Application.DoEvents();
            bool gated=false;foreach(var control in All(form))if(control is System.Windows.Forms.Button && control.Text=="Enable controls above to Run")gated=!control.Enabled;Check(gated,"live button disabled before explicit enable");
            foreach(var c in All(form))if(c is System.Windows.Forms.TabControl)((System.Windows.Forms.TabControl)c).SelectedIndex=1;
            System.Windows.Forms.Button button=null;foreach(var c in All(form))if(c.Text=="Check for updates")button=(System.Windows.Forms.Button)c;
            button.PerformClick();System.Windows.Forms.Application.DoEvents();
            bool found=false;foreach(var c in All(form))if(c is System.Windows.Forms.TextBox&&c.Text.Contains(failure?"UPDATE: Update failed:":"UPDATE: Up to date:"))found=true;
            Check(found&&button.Enabled&&button.Text=="Check for updates",failure?"update failure logged and retry button restored":"up-to-date result logged and button restored");
            foreach(int width in new[]{900,1080,1280}){form.Width=width;System.Windows.Forms.Application.DoEvents();Check(button.Parent.ClientRectangle.Contains(button.Bounds),"update button inside parent at width "+width);}
            form.Close();
        }
        SynchronizationContext.SetSynchronizationContext(null);
    }
    static int passed;
    static Decision D(){return new Decision{action="move",direction="forward",duration_ms=30,dx=0,dy=0,slot=1,confidence=.9,reason="Clear floor ahead"};}
    static void Check(bool value,string name){if(!value)throw new Exception("FAIL: "+name);passed++;Console.WriteLine("PASS: "+name);}
    static void Reject(Action action,string name){try{action();}catch{passed++;Console.WriteLine("PASS: "+name);return;}throw new Exception("FAIL: "+name);}
    [STAThread] public static void Main(){
        // These console tests await HTTP synchronously, without a WinForms message loop.
        SynchronizationContext.SetSynchronizationContext(null);
        var bounds=new System.Drawing.Rectangle(100,100,800,600);
        Check(Policy.MouseStaysInside(bounds,new System.Drawing.Point(500,400),10,-10),"centered game mouse movement allowed");
        Check(!Policy.MouseStaysInside(bounds,new System.Drawing.Point(50,400),10,0),"pointer outside game rejected");
        Check(!Policy.MouseStaysInside(bounds,new System.Drawing.Point(895,400),10,0),"movement beyond right game edge rejected");
        Check(!Policy.MouseStaysInside(bounds,new System.Drawing.Point(105,400),-10,0),"movement beyond left game edge rejected");
        var j=Ollama.Json();string valid=j.Serialize(D());Check(Policy.Parse(valid).action=="move","valid response parsed");
        Reject(()=>Policy.Parse("{\"action\":\"move\"}"),"missing fields rejected");
        Reject(()=>Policy.Parse(valid.TrimEnd('}')+",\"command\":\"powershell\"}"),"extra command rejected");
        Reject(()=>Policy.Parse("not JSON"),"rambling rejected");
        Reject(()=>Policy.Parse(valid.Replace("\"duration_ms\":30","\"duration_ms\":30.5")),"fractional duration rejected");
        Reject(()=>Policy.Parse(valid.Replace("\"confidence\":0.9","\"confidence\":\"0.9\"")),"coerced confidence rejected");
        var d=D();d.action="shell";Reject(()=>Policy.Validate(d),"unknown action rejected");
        d=D();d.action="look";Check(!Policy.HasInput(d),"zero camera movement recognized as no input");
        d.dx=40;Check(Policy.HasInput(d)&&Policy.Describe(d).Contains("dx=40"),"camera movement reported explicitly");
        d=D();d.duration_ms=0;Check(!Policy.HasInput(d),"zero-duration movement recognized as no input");
        d=D();d.duration_ms=1001;Reject(()=>Policy.Validate(d),"long hold rejected");
        d=D();d.dx=121;Reject(()=>Policy.Validate(d),"large mouse movement rejected");
        d=D();d.confidence=Double.NaN;Reject(()=>Policy.Validate(d),"NaN confidence rejected");
        d=D();d.slot=0;Reject(()=>Policy.Validate(d),"invalid hotbar slot rejected");
        Reject(()=>Policy.Gate(D(),false,true,false,20),"preview cannot send controls");
        Reject(()=>Policy.Gate(D(),true,false,false,20),"wrong focus rejected");
        Reject(()=>Policy.Gate(D(),true,true,true,20),"emergency stop rejected");
        Reject(()=>Policy.Gate(D(),true,true,false,8001),"stale screenshot rejected");
        d=D();d.confidence=.2;Reject(()=>Policy.Gate(d,true,true,false,1),"low confidence rejected");
        var io=new FakeControls();var ex=new Executor(io);ex.Execute(D(),true,1,CancellationToken.None);Check(io.events.Count==2&&io.events[1]=="key:17:False","normal key released");
        io=new FakeControls{loseFocusOnDown=true};ex=new Executor(io);Reject(()=>ex.Execute(D(),true,1,CancellationToken.None),"mid-action focus loss interrupts");Check(io.events[io.events.Count-1]=="key:17:False","focus loss releases held key");
        io=new FakeControls{failOnDown=true};ex=new Executor(io);Reject(()=>ex.Execute(D(),true,1,CancellationToken.None),"input failure reported");Check(io.events[io.events.Count-1]=="key:17:False","failed input attempts release");
        io=new FakeControls();ex=new Executor(io);var cts=new CancellationTokenSource();cts.Cancel();Reject(()=>ex.Execute(D(),true,1,cts.Token),"cancelled request blocked");Check(io.events.Count==0,"no late key after stop");
        io=new FakeControls{loseFocusOnDown=true};ex=new Executor(io);d=D();d.action="attack";Reject(()=>ex.Execute(d,true,1,CancellationToken.None),"mouse interrupted");Check(io.events[io.events.Count-1]=="mouse:4","mouse released on interruption");
        io=new FakeControls();ex=new Executor(io);d=D();d.action="look";d.dx=15;d.dy=-7;ex.Execute(d,true,1,CancellationToken.None);Check(io.events[0]=="mouse:8193","non-coalesced relative look sent");
        Check(io.totalX==15&&io.totalY==-7,"smooth movement preserves exact signed distance");
        Check(io.events.Count==12,"camera movement distributed over multiple frames");
        io=new FakeControls{loseFocusOnMove=true};ex=new Executor(io);Reject(()=>ex.Execute(d,true,1,CancellationToken.None),"smooth camera stops on focus loss");Check(io.events.Count==1,"no additional mouse events after focus loss");
        var fake=new FakeHttp("{\"message\":{\"content\":\"{\\\"reply\\\":\\\"hello\\\"}\"},\"done_reason\":\"stop\"}");
        using(var api=new Ollama(fake)){api.Test("qwen3-vl:2b-instruct",CancellationToken.None).GetAwaiter().GetResult();Check(fake.uri.Host=="127.0.0.1","local endpoint only");Check(fake.request.Contains("\"num_predict\":32"),"test response token cap");}
        fake=new FakeHttp(j.Serialize(new{message=new{content=valid},done_reason="stop"}));
        using(var api=new Ollama(fake)){var answer=api.Decide("test","look","aGVsbG8=","",CancellationToken.None).GetAwaiter().GetResult();Check(answer.action=="move","structured API response handled");Check(fake.request.Contains("\"num_predict\":192")&&fake.request.Contains("\"keep_alive\":\"10m\""),"bounded generation and warm model");Check(fake.request.Contains("additionalProperties"),"schema sent to model");}
        fake=new FakeHttp(j.Serialize(new{message=new{content=valid},done_reason="length"}));
        using(var api=new Ollama(fake)){Reject(()=>api.Decide("test","look","image","",CancellationToken.None).GetAwaiter().GetResult(),"truncated responses never executed");}
        fake=new FakeHttp("{\"models\":[{\"name\":\"local\"},{\"name\":\"remote\",\"remote_host\":\"https://example.com\"}]}");
        using(var api=new Ollama(fake)){Check(api.Models(CancellationToken.None).GetAwaiter().GetResult().Count==1,"remote models excluded");}
        Check(System.Runtime.InteropServices.Marshal.SizeOf(typeof(Native.INPUT))==(IntPtr.Size==8?40:28),"Windows input structure size");
        Check(new PilotSettings().automaticDownloads,"automatic downloading enabled by default");
        Check(Updater.VersionOf("1.5")==Updater.VersionOf("1.5.0"),"versions normalized without false update");
        Reject(()=>Updater.VersionOf("../evil"),"version path traversal rejected");
        string temp=Path.Combine(Path.GetTempPath(),"BlockPilotUpdateTests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
        try{
            string staged=Path.Combine(temp,"fixture.exe"),target=Path.Combine(temp,"BlockPilot.exe");
            byte[] bytes=new byte[2048];bytes[0]=77;bytes[1]=90;bytes[100]=42;File.WriteAllBytes(staged,bytes);
            var release=new ReleaseInfo{version="99.0",size=bytes.Length,sha256=Updater.Hash(staged),url=Updater.SourceRoot+"releases/99.0/BlockPilot.exe"};
            Updater.Validate(release);Updater.Verify(staged,release);Check(true,"valid checksum verified");
            release.url="https://evil.example/BlockPilot.exe";Reject(()=>Updater.Validate(release),"untrusted update origin rejected");release.url=Updater.SourceRoot+"releases/99.0/BlockPilot.exe";
            release.sha256=new string('0',64);Reject(()=>Updater.Verify(staged,release),"checksum mismatch rejected");release.sha256=Updater.Hash(staged);
            using(var update=new Updater(new UpdateHttp(bytes))){string downloaded=update.Download(release,temp,CancellationToken.None).GetAwaiter().GetResult();Check(Updater.Hash(downloaded)==release.sha256,"download staged and verified");}
            File.WriteAllText(target,"OLD APP");File.WriteAllText(Path.Combine(temp,"BlockPilot-settings.json"),"SETTINGS");File.WriteAllText(Path.Combine(temp,"BlockPilot-diagnostics.txt"),"LOGS");
            Updater.ReplaceInstalled(temp,staged,release);
            Check(Updater.Hash(target)==release.sha256&&File.ReadAllText(Path.Combine(temp,"BlockPilot.previous.exe"))=="OLD APP","atomic replacement retains previous app");
            Check(File.ReadAllText(Path.Combine(temp,"BlockPilot-settings.json"))=="SETTINGS"&&File.ReadAllText(Path.Combine(temp,"BlockPilot-diagnostics.txt"))=="LOGS","updates preserve settings and logs");
            string link=Path.Combine(temp,"TestShortcut.lnk");
            try{string returnedTarget=Updater.CreateShortcut(target,temp,link);bool matches=String.Equals(Path.GetFullPath(returnedTarget),Path.GetFullPath(target),StringComparison.OrdinalIgnoreCase);if(!matches||!File.Exists(link))Console.WriteLine("SHORTCUT DIAGNOSTIC target="+target+" returned="+returnedTarget+" fileExists="+File.Exists(link));Check(matches&&File.Exists(link),"Windows desktop-shortcut writer creates correct target");}
            catch(System.Reflection.TargetInvocationException e){if(!(e.InnerException is System.Runtime.InteropServices.COMException))throw;Console.WriteLine("SKIP: Windows shortcut COM save unavailable in this execution environment ("+e.InnerException.HResult.ToString("X")+"). Verify desktop shortcut outside the sandbox.");}
            catch(IOException e){if(!temp.Contains("#!sandbox.")||!e.Message.StartsWith("Windows did not create the desktop shortcut file."))throw;Console.WriteLine("SKIP: sandbox COM returned from Save without creating a shortcut; production now reports this failure explicitly. Desktop shortcut integration remains unverified.");}
            release.sha256=new string('0',64);Reject(()=>Updater.ReplaceInstalled(temp,staged,release),"bad update rejected before replacement");Check(Updater.Hash(target)!=release.sha256,"installed app survives rejected update");release.sha256=Updater.Hash(staged);
            using(var update=new Updater(new UpdateHttp(System.Text.Encoding.UTF8.GetBytes(j.Serialize(release))))){Check(update.Check(CancellationToken.None).GetAwaiter().GetResult().version=="99.0","manifest parsed through HTTP");}
            var missing=new UpdateHttp(new byte[0]){status=HttpStatusCode.NotFound};using(var update=new Updater(missing)){Reject(()=>update.Check(CancellationToken.None).GetAwaiter().GetResult(),"missing feed handled without modifying app");}
        }finally{foreach(string path in Directory.GetFiles(temp,"*",SearchOption.AllDirectories))File.Delete(path);foreach(string dir in Directory.GetDirectories(temp))Directory.Delete(dir);Directory.Delete(temp);}
        var plannerHttp=new FakeHttp("{\"message\":{\"content\":\"{\\\"goal\\\":\\\"Approach the tree\\\",\\\"reason\\\":\\\"Tree ahead across clear ground\\\"}\"},\"done_reason\":\"stop\"}");
        using(var planner=new Ollama(plannerHttp)){Check(planner.Plan("test","Gather wood","image","",CancellationToken.None).GetAwaiter().GetResult()=="Approach the tree","bounded planner goal parsed");Check(plannerHttp.request.Contains("\"num_predict\":256"),"planner output capped");}
        plannerHttp=new FakeHttp("{\"message\":{\"content\":\"{\\\"goal\\\":\\\"\\\"}\"},\"done_reason\":\"stop\"}");
        using(var planner=new Ollama(plannerHttp)){Reject(()=>planner.Plan("test","Gather wood","image","",CancellationToken.None).GetAwaiter().GetResult(),"empty planner goal rejected");}
        var saved=Ollama.Json().Deserialize<PilotSettings>(Ollama.Json().Serialize(new PilotSettings{autoPlan=true,model="chosen-model",steps=30}));Check(saved.autoPlan&&saved.model=="chosen-model"&&saved.steps==30,"planning preferences round trip");
        Check(Policy.ActionGoal("Cut tree","Approach trunk",true).Contains("Cut tree")&&Policy.ActionGoal("Cut tree","Approach trunk",true).Contains("Approach trunk"),"action retains original objective and advisory subgoal");Check(Policy.ActionGoal("Select slot 3","ignored",false)=="Select slot 3","manual objective unchanged");
        var zero=D();zero.action="look";zero.dx=0;zero.dy=0;Reject(()=>Policy.Gate(zero,true,true,false,1),"zero look cannot pass execution gate");zero=D();zero.duration_ms=0;Reject(()=>Policy.Gate(zero,true,true,false,1),"zero duration cannot pass execution gate");
        var heldAction=D();heldAction.duration_ms=1000;Policy.Validate(heldAction);Check(true,"one second movement allowed");heldAction.action="attack";heldAction.duration_ms=2000;Policy.Validate(heldAction);Check(true,"two second attack allowed");heldAction.duration_ms=2001;Reject(()=>Policy.Validate(heldAction),"attack duration bounded");heldAction.action="use";heldAction.duration_ms=301;Reject(()=>Policy.Validate(heldAction),"item use keeps short limit");
        io=new FakeControls();ex=new Executor(io);heldAction.action="attack";heldAction.duration_ms=2000;using(var cancelHold=new CancellationTokenSource()){cancelHold.CancelAfter(100);Reject(()=>ex.Execute(heldAction,true,1,cancelHold.Token),"long attack responds to cancellation");Check(io.events[io.events.Count-1]=="mouse:4","long attack releases on cancellation");}
        io=new FakeControls();ex=new Executor(io);heldAction.action="move";heldAction.duration_ms=1000;var holdClock=System.Diagnostics.Stopwatch.StartNew();ex.Execute(heldAction,true,1,CancellationToken.None);Check(holdClock.ElapsedMilliseconds>=1000&&io.events[io.events.Count-1]=="key:17:False","one second movement lasts and releases");
        var legacyBudget=new PilotSettings{steps=30};legacyBudget.UpgradeBudgets();Check(legacyBudget.steps==500,"old budget migrates to 500");legacyBudget.steps=2000;legacyBudget.UpgradeBudgets();Check(legacyBudget.steps==2000,"custom budget survives subsequent startups");
        var schemaRoot=Ollama.Json().Deserialize<Dictionary<string,object>>(Ollama.Json().Serialize(Policy.ActionSchema()));int schemaCases=0;
        foreach(var item in (System.Collections.IEnumerable)schemaRoot["anyOf"]){var branch=(Dictionary<string,object>)item;var props=(Dictionary<string,object>)branch["properties"];var actionProp=(Dictionary<string,object>)props["action"];string name=null;foreach(var a in (System.Collections.IEnumerable)actionProp["enum"])name=(string)a;var directionProp=(Dictionary<string,object>)props["direction"];bool allowsNone=false;foreach(var direction in (System.Collections.IEnumerable)directionProp["enum"])if((string)direction=="none")allowsNone=true;Check(allowsNone!=(name=="move"),"schema direction rules for "+name);var durationProp=(Dictionary<string,object>)props["duration_ms"];bool timed=name=="move"||name=="attack"||name=="use"||name=="jump"||name=="wait";Check((int)durationProp["maximum"]==(timed?Policy.DurationLimit(name):0),"schema duration rules for "+name);schemaCases++;}Check(schemaCases==8,"all action variants constrained");
        Check(Policy.RetryRejected(true,1)&&Policy.RetryRejected(true,2)&&!Policy.RetryRejected(true,3)&&!Policy.RetryRejected(false,1),"invalid-reply retries bounded and preview never retries");
        var badMove=D();badMove.direction="none";var badHttp=new FakeHttp(j.Serialize(new{message=new{content=j.Serialize(badMove)},done_reason="stop"}));
        using(var badApi=new Ollama(badHttp)){bool typed=false;try{badApi.Decide("test","move","image","",CancellationToken.None).GetAwaiter().GetResult();}catch(DecisionRejectedException){typed=true;}Check(typed,"missing movement direction enters recoverable rejection path");}
        int validCycles=0,invalidCycles=0;var simIo=new FakeControls();var simExecutor=new Executor(simIo);var simHttp=new FakeHttp("");
        using(var simApi=new Ollama(simHttp)){for(int cycle=0;cycle<500;cycle++){var command=D();command.duration_ms=1;if(cycle%2==0)command.action="attack";bool invalid=cycle%10==0;if(invalid){command.action="move";command.direction="none";}simHttp.response=j.Serialize(new{message=new{content=j.Serialize(command)},done_reason="stop"});int beforeEvents=simIo.events.Count;try{var reply=simApi.Decide("test","test","image","",CancellationToken.None).GetAwaiter().GetResult();simExecutor.Execute(reply,true,1,CancellationToken.None);validCycles++;}catch(DecisionRejectedException){if(simIo.events.Count!=beforeEvents)throw new Exception("Rejected reply sent input");invalidCycles++;}}}
        Check(validCycles==450&&invalidCycles==50&&simIo.events.Count==900,"500-cycle simulated model-to-input integration: valid actions released, invalid actions send nothing");
        foreach(var mapping in new Dictionary<string,int>{{"forward",17},{"back",31},{"left",30},{"right",32}}){var keyIo=new FakeControls();var action=D();action.direction=mapping.Key;action.duration_ms=1;new Executor(keyIo).Execute(action,true,1,CancellationToken.None);Check(keyIo.events.Count==2&&keyIo.events[0]=="key:"+mapping.Value+":True"&&keyIo.events[1]=="key:"+mapping.Value+":False","WASD mapping and release: "+mapping.Key);}
        var walk=D();walk.duration_ms=1000;
        var turnRight=Navigation.Resolve(walk,"right","clear","far");Check(turnRight.action=="look"&&turnRight.dx>0&&turnRight.duration_ms==0,"target right produces turn not forward movement");
        var turnLeft=Navigation.Resolve(walk,"left","clear","near");Check(turnLeft.action=="look"&&turnLeft.dx<0,"target left turns left");
        Check(Navigation.Resolve(walk,"center","clear","near").duration_ms==250,"near target shortens move");Check(Navigation.Resolve(walk,"center","clear","far").duration_ms==1000,"clear distant target retains one second movement");Check(walk.action=="move"&&walk.duration_ms==1000,"navigation leaves requested object unchanged");
        foreach(string path in new[]{"blocked","hazard","unknown"})Check(Navigation.Resolve(walk,"center",path,"far").action=="stop","no walking on "+path+" route");
        Check(Navigation.Resolve(walk,"not_visible","clear","far").action=="stop","missing target prevents blind approach");Check(Navigation.Resolve(walk,"center","clear","unknown").action=="stop","unknown distance stops approach");
        Reject(()=>Navigation.Resolve(walk,"somewhere","clear","far"),"invalid target location rejected");Check(!Navigation.NeedsReview(2)&&Navigation.NeedsReview(3),"route reviewed after third consecutive move");
        var navRaw=j.Deserialize<Dictionary<string,object>>(j.Serialize(walk));navRaw["target_side"]="right";navRaw["path"]="clear";navRaw["distance"]="far";
        var navHttp=new FakeHttp(j.Serialize(new{message=new{content=j.Serialize(navRaw)},done_reason="stop"}));using(var navApi=new Ollama(navHttp)){var command=navApi.Decide("test","Approach tree","image","",CancellationToken.None,true).GetAwaiter().GetResult();Check(command.action=="look"&&command.dx>0&&navHttp.request.Contains("target_side"),"grounded API request and parser steer before walking");}
        navRaw.Remove("distance");Reject(()=>Policy.Parse(j.Serialize(navRaw),true),"grounded movement cannot omit route evidence");
        Reject(()=>Policy.Parse(j.Serialize(walk),true),"old ungrounded movement rejected in auto-plan");Check(Policy.Parse(j.Serialize(walk)).action=="move","manual movement remains supported without target assessment");
        int routeCases=0;foreach(string side in new[]{"left","center","right","not_visible"})foreach(string path in new[]{"clear","blocked","hazard","unknown"})foreach(string distance in new[]{"near","far","unknown"}){var resolved=Navigation.Resolve(walk,side,path,distance);if(resolved.action=="move"&&(side!="center"||path!="clear"||distance=="unknown"))throw new Exception("Blind movement allowed");routeCases++;}Check(routeCases==48,"48 navigation combinations never walk with missing target or unsafe route");

        TestMotion();
        EfficiencyTests.Run(Check,Reject);
        CheckUpdateUi(false);CheckUpdateUi(true);
        Console.WriteLine(passed+" tests passed. No real inputs or screenshots used.");
    }
    static MotionCommand M(string name,double amount,string phase="travel"){return new MotionCommand{command=name,amount=amount,phase=phase,target_side="center",path="clear",confidence=.95,reason="Visible clear route"};}
    static int TotalMs(MotionPlan p){int total=0;foreach(var d in p.inputs)total+=d.duration_ms;return total;}
    static void TestMotion(){
        var j=Ollama.Json();int combinations=0;
        foreach(var entry in Motion.Commands)foreach(double amount in entry.Value)foreach(string phase in new[]{"travel","fine"})foreach(int pixels in new[]{30,180,720})foreach(int milliseconds in new[]{100,250,1000}){
            var c=M(entry.Key,amount,phase);var parsed=Motion.Parse(j.Serialize(c));var p=Motion.Compile(parsed,pixels,milliseconds);
            if(p.inputs.Count<1||p.inputs.Count>8)throw new Exception("Unbounded motion");
            foreach(var d in p.inputs){Policy.Validate(d);if(d.action!="stop"&&d.action!="wait"&&!Policy.HasInput(d))throw new Exception("Empty motion input");}
            if(Motion.Walking(entry.Key)&&TotalMs(p)>2000)throw new Exception("Unbounded walk");combinations++;
        }
        Check(combinations>800,"all motion amounts, phases and calibration extremes compile to valid bounded inputs ("+combinations+" cases)");
        Check(TotalMs(Motion.Compile(M("walk_forward",4),180,250))==1000,"four-block travel uses one second, no near-target 250ms clamp");
        Check(TotalMs(Motion.Compile(M("walk_forward",8),180,250))==2000,"eight-block travel uses two seconds");
        Check(TotalMs(Motion.Compile(M("walk_forward",4,"fine"),180,250))==250,"fine phase limits distance to one estimated block");
        foreach(var pair in new Dictionary<string,string>{{"walk_forward","forward"},{"walk_back","back"},{"strafe_left","left"},{"strafe_right","right"}})Check(Motion.Compile(M(pair.Key,1),180,250).inputs[0].direction==pair.Value,"motion mapping: "+pair.Key);
        var right=Motion.Compile(M("turn_right",30),180,250);Check(right.inputs[0].dx==60,"30-degree turn uses saved pixel calibration");
        Check(Motion.Compile(M("turn_left",30),180,250).inputs[0].dx==-60,"left degree turn sign");
        Check(Motion.Compile(M("look_up",30),180,250).inputs[0].dy==-60&&Motion.Compile(M("look_down",30),180,250).inputs[0].dy==60,"vertical degree signs");
        Check(Motion.Compile(M("turn_right",90,"fine"),180,250).inputs[0].dx==10,"fine aiming clamps to five degrees");
        foreach(string wrong in new[]{"look_up","look_down","turn_right"}){var c=M(wrong,2,"fine");c.target_side="left";var corrected=Motion.Compile(c,180,250).inputs[0];Check(corrected.dx<0&&corrected.dy==0,"target-left evidence corrects mismatched aim: "+wrong);}
        var wrongLeft=M("turn_left",30);wrongLeft.target_side="right";Check(Motion.Compile(wrongLeft,180,250).inputs[0].dx>0,"target-right evidence corrects wrong horizontal direction");
        foreach(string side in new[]{"left","right"}){var c=M("walk_forward",4);c.target_side=side;var p=Motion.Compile(c,180,250);Check(p.inputs[0].action=="look"&&Math.Sign(p.inputs[0].dx)==(side=="left"?-1:1),"off-center travel aligns first: "+side);}
        foreach(string path in new[]{"blocked","hazard","unknown"}){var c=M("walk_forward",4);c.path=path;Check(Motion.Compile(c,180,250).inputs[0].action=="stop","motion rejects "+path+" route");}
        var unseen=M("walk_forward",4);unseen.target_side="not_visible";Check(Motion.Compile(unseen,180,250).inputs[0].action=="stop","motion rejects unseen target");
        Reject(()=>Motion.Parse(j.Serialize(new{command="walk_forward",amount=4})),"incomplete motion rejected");
        Reject(()=>Motion.Parse(j.Serialize(M("walk_forward",999))),"unsupported distance rejected");
        Reject(()=>Motion.Parse(j.Serialize(M("teleport",1))),"unknown macro rejected");
        var invalid=M("turn_right",30);invalid.confidence=Double.NaN;Reject(()=>Motion.Validate(invalid),"NaN motion confidence rejected");
        Reject(()=>Motion.Compile(M("walk_forward",1),0,250),"invalid calibration rejected");
        var extra=j.Deserialize<Dictionary<string,object>>(j.Serialize(M("turn_right",30)));extra["script"]="ignored";Reject(()=>Motion.Parse(j.Serialize(extra)),"extra motion fields rejected");
        extra.Remove("script");extra["amount"]="30";Reject(()=>Motion.Parse(j.Serialize(extra)),"string motion amount rejected");
        var io=new FakeControls();var executor=new Executor(io);var travel=Motion.Compile(M("walk_forward",8),180,250);
        Reject(()=>Motion.Execute(executor,travel,false,1,CancellationToken.None),"macro preview sends no inputs");Check(io.events.Count==0,"preview macro emitted zero events");
        Reject(()=>Motion.Execute(executor,travel,true,9000,CancellationToken.None),"stale macro rejected");Check(io.events.Count==0,"stale macro emitted zero events");
        var low=M("walk_forward",4);low.confidence=.5;Reject(()=>Motion.Execute(executor,Motion.Compile(low,180,250),true,1,CancellationToken.None),"low confidence macro rejected");
        using(var cancel=new CancellationTokenSource()){cancel.CancelAfter(80);Reject(()=>Motion.Execute(executor,travel,true,1,cancel.Token),"two-second macro cancels during first segment");}Check(io.events.Count==2&&io.events[1]=="key:17:False","canceled macro releases W and skips remaining segments");
        io=new FakeControls{loseFocusOnDown=true};Reject(()=>Motion.Execute(new Executor(io),travel,true,1,CancellationToken.None),"macro stops on focus loss");Check(io.events.Count==2&&io.events[1]=="key:17:False","focus loss releases macro key");
        io=new FakeControls{emergency=true};Reject(()=>Motion.Execute(new Executor(io),travel,true,1,CancellationToken.None),"F8 prevents macro start");Check(io.events.Count==0,"F8 macro emitted zero events");
        io=new FakeControls();Reject(()=>Motion.Execute(new Executor(io),travel,true,7600,CancellationToken.None),"observation age continues across macro segments");Check(io.events.Count==2&&io.events[1]=="key:17:False","stale second segment sends no further input");
        io=new FakeControls();var clock=System.Diagnostics.Stopwatch.StartNew();Motion.Execute(new Executor(io),travel,true,1,CancellationToken.None);Check(clock.ElapsedMilliseconds>=2000&&io.events.Count==4&&io.events[3]=="key:17:False","two-second travel completes both segments and releases");
        io=new FakeControls();Motion.Execute(new Executor(io),Motion.Compile(M("turn_left",90),720,250),true,1,CancellationToken.None);Check(io.totalX==-720&&io.totalY==0,"large turn segments sum to calibrated displacement");
        io=new FakeControls{loseFocusOnMove=true};Reject(()=>Motion.Execute(new Executor(io),right,true,1,CancellationToken.None),"turn stops immediately after focus loss");Check(io.totalX<60,"interrupted turn does not finish displacement");
        Check(Motion.SelectModel("fine-model","travel-model",false)=="travel-model"&&Motion.SelectModel("fine-model","travel-model",true)=="fine-model"&&Motion.SelectModel("one-model","",false)=="one-model","travel/fine roles select distinct models or same-model default");
        var legacy=j.Deserialize<PilotSettings>("{\"model\":\"existing\",\"autoPlan\":true,\"steps\":500}");Check(legacy.model=="existing"&&legacy.autoPlan&&legacy.motionCommands&&legacy.pixelsPer90==180&&legacy.millisecondsPerBlock==250,"old settings preserve working choices and gain motion defaults");
        legacy.plannerModel="travel-model";legacy.pixelsPer90=360;legacy.millisecondsPerBlock=300;var loaded=j.Deserialize<PilotSettings>(j.Serialize(legacy));Check(loaded.plannerModel=="travel-model"&&loaded.pixelsPer90==360&&loaded.millisecondsPerBlock==300,"model roles and calibration persist");
        var fake=new FakeHttp(j.Serialize(new{message=new{content=j.Serialize(M("walk_forward",4))},done_reason="stop"}));using(var api=new Ollama(fake)){var c=api.Command("travel-model","Approach tree","image","",CancellationToken.None).GetAwaiter().GetResult();Check(TotalMs(Motion.Compile(c,180,250))==1000&&fake.request.Contains("travel-model")&&fake.request.Contains("images"),"motion API uses selected model, image and constrained command schema");}
        fake=new FakeHttp(j.Serialize(new{message=new{content=j.Serialize(M("walk_forward",4))},done_reason="length"}));using(var api=new Ollama(fake)){bool typed=false;try{api.Command("test","goal","image","",CancellationToken.None).GetAwaiter().GetResult();}catch(DecisionRejectedException){typed=true;}Check(typed,"truncated motion enters bounded rejection recovery");}
    }
}













