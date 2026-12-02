using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using BlockPilot;
class SequenceHttp:HttpMessageHandler {
    public int calls;readonly Queue<string> responses;
    public SequenceHttp(params string[] values){responses=new Queue<string>(values);}
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token){calls++;return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(responses.Dequeue())});}
}
public static class EfficiencyTests {
    static CoordinateReading C(int x,int z=0){return new CoordinateReading{visible=true,clear=true,x=x,y=64,z=z,confidence=.99};}
    static MotionCommand M(string command,double amount){return new MotionCommand{command=command,amount=amount,phase="travel",target_side="center",path="clear",confidence=.95,reason="Clear route"};}
    public static void Run(Action<bool,string> check,Action<Action,string> reject){
        var j=Ollama.Json();
        check(Calibration.Walking(C(0),C(3),C(6),750)==250,"automatic calibration derives ms/block from consistent HUD displacement");
        check(Calibration.Walking(C(0),C(-3),C(-6),750)==250,"negative direction calibration supported");
        check(Calibration.Walking(C(0,0),C(2,2),C(4,4),750)==265,"diagonal displacement uses horizontal distance");
        reject(()=>Calibration.Walking(C(0),C(0),C(0),750),"stationary calibration rejected");
        reject(()=>Calibration.Walking(C(0),C(3),C(0),750),"reversed calibration rejected");
        reject(()=>Calibration.Walking(C(0),C(3),C(9),750),"inconsistent speed rejected");
        reject(()=>Calibration.Walking(C(0),C(30),C(60),750),"implausible speed rejected");
        var height=C(3);height.y=65;reject(()=>Calibration.Walking(C(0),height,C(6),750),"height-changing calibration rejected");
        var unsafeReading=C(0);unsafeReading.clear=false;reject(()=>Calibration.Validate(unsafeReading),"unclear calibration route rejected");
        unsafeReading=C(0);unsafeReading.visible=false;reject(()=>Calibration.Validate(unsafeReading),"missing coordinate HUD rejected");
        unsafeReading=C(0);unsafeReading.confidence=.89;reject(()=>Calibration.Validate(unsafeReading),"uncertain coordinate OCR rejected");
        unsafeReading=C(0);unsafeReading.confidence=Double.NaN;reject(()=>Calibration.Validate(unsafeReading),"NaN coordinate confidence rejected");
        unsafeReading=C(Int32.MinValue);reject(()=>Calibration.Validate(unsafeReading),"coordinate overflow rejected without abs overflow");
        reject(()=>Calibration.Parse("{\"visible\":true}"),"incomplete coordinate reply rejected");
        var raw=j.Deserialize<Dictionary<string,object>>(j.Serialize(C(0)));raw["x"]="0";reject(()=>Calibration.Parse(j.Serialize(raw)),"string coordinates rejected");raw["x"]=0;raw["extra"]=1;reject(()=>Calibration.Parse(j.Serialize(raw)),"extra coordinate fields rejected");
        check(Calibration.Parse(j.Serialize(C(-12))).x==-12,"signed coordinate JSON accepted");
        using(var black=new Bitmap(96,54))using(var white=new Bitmap(96,54)){
            using(var g=Graphics.FromImage(white))g.Clear(Color.White);
            var a=new FrameSignature(black);check(a.Difference(new FrameSignature(black))==0,"identical frame signature has zero change");check(a.Difference(new FrameSignature(white))>.99,"changed frame signature detected");
            var s=new EfficiencySession();s.Observe(black);var plan=Motion.Compile(M("walk_forward",4),180,250);
            for(int i=0;i<3;i++){s.Executed(plan,1000);s.Observe(black);}check(s.Unchanged==3&&s.Review&&!s.Pause,"three unchanged movements request route reassessment");
            s.Observe(black);check(s.Unchanged==3,"retry without execution does not count as stalled movement");
            s.Planned(3);for(int i=0;i<3;i++){s.Executed(plan,1000);s.Observe(black);}check(s.Pause,"six unchanged movements pause rather than repeat indefinitely");
            s.Executed(plan,1000);s.Observe(white);check(s.Unchanged==0&&!s.Pause,"visible change resets unchanged counter");
        }
        var session=new EfficiencySession();check(session.ShouldPlan(0,true),"initial planner request retained");session.Planned(0);check(!session.ShouldPlan(3,false)&&!session.ShouldPlan(12,false)&&session.ShouldPlan(24,false),"planner refreshes at 24 cycles instead of every three movements");check(session.ShouldPlan(1,true),"forced replan remains immediate");
        var right=Motion.Compile(M("turn_right",30),180,250);session.Executed(right,180);var left=M("turn_left",30);var adjusted=session.Adjust(left);check(adjusted.amount==5&&adjusted.phase=="fine"&&left.amount==30,"turn reversal damped without mutating original command");
        session.Executed(Motion.Compile(adjusted,180,250),180);session.Executed(right,180);session.Executed(Motion.Compile(left,180,250),180);check(session.Review,"repeated alternating turns request replanning");
        var uncertain=M("walk_forward",8);uncertain.confidence=.8;check(session.Adjust(uncertain).amount==1,"uncertain travel capped at one estimated block");check(session.Adjust(M("walk_forward",8)).amount==8,"confident requested stride preserved");
        var mislabeled=M("turn_right",30);mislabeled.phase="fine";var reconciled=new EfficiencySession().Adjust(mislabeled);check(reconciled.phase=="travel"&&Motion.Compile(reconciled,180,250).inputs[0].dx==60,"large turn with contradictory fine label retains requested angle");
        mislabeled=M("walk_forward",8);mislabeled.phase="fine";check(Motion.Compile(new EfficiencySession().Adjust(mislabeled),180,250).inputs[0].duration_ms==250,"phase reconciliation never enlarges near-target walking");
        check(EfficiencySession.ImageWidth(960,false,false)==480&&EfficiencySession.ImageWidth(960,true,false)==960&&EfficiencySession.ImageWidth(640,false,true)==640,"adaptive resolution restores detail for fine control and retries");
        check(EfficiencySession.RetryStale(true,0)&&EfficiencySession.RetryStale(true,1)&&!EfficiencySession.RetryStale(true,2)&&!EfficiencySession.RetryStale(false,0),"stale retries bounded and preview does not execute recovery");
        check(Motion.EfficientPrompt.Length<Motion.Prompt.Length,"compact prompt is shorter than 1.7 prompt");
        check(Object.ReferenceEquals(Motion.EfficientSchema(true),Motion.EfficientSchema(true)),"phase schema reused without rebuilding");
        var schema=(Dictionary<string,object>)Motion.EfficientSchema(true);int fineBranches=0;
        foreach(var item in (System.Collections.IEnumerable)schema["anyOf"]){var props=(Dictionary<string,object>)((Dictionary<string,object>)item)["properties"];var cmd=(Dictionary<string,object>)props["command"];string name=((System.Collections.IEnumerable)cmd["enum"]).Cast<object>().Select(o=>(string)o).First();var encoded=j.Deserialize<Dictionary<string,object>>(j.Serialize(props["amount"]));if(Motion.Walking(name)||name.StartsWith("turn_")||name.StartsWith("look_")){foreach(var n in (System.Collections.IEnumerable)encoded["enum"])if(Convert.ToDouble(n)>(Motion.Walking(name)?1:5))throw new Exception("Oversized fine schema action");}fineBranches++;}
        check(fineBranches==14,"all 14 command types preserved in constrained fine schema");
        check(Motion.Summary(Motion.Compile(M("walk_forward",8),180,250)).Contains("ms=2000"),"compact history records effective duration");
        var stats=new InferenceStats();stats.Observe(new Dictionary<string,object>{{"message",new object()},{"prompt_eval_count",100},{"eval_count",40},{"load_duration",1000000000L}},2.5);check(stats.calls==1&&stats.inputTokens==100&&stats.outputTokens==40&&stats.loadSeconds==1&&stats.wallSeconds==2.5,"inference token and loading metrics counted");stats.Observe(new Dictionary<string,object>(),1);check(stats.calls==1,"non-inference requests excluded from model call count");stats.Reset();check(stats.calls==0&&stats.outputTokens==0,"session inference counters reset");
        string report=Path.Combine(Path.GetTempPath(),"BlockPilot-report-test-"+Guid.NewGuid()+".json");try{session.Outcome="Test stop";session.Save(report,stats);var saved=j.Deserialize<Dictionary<string,object>>(File.ReadAllText(report));check((string)saved["outcome"]=="Test stop"&&saved.ContainsKey("inputMilliseconds")&&saved.ContainsKey("inference"),"session report preserves outcome and efficiency metrics");}finally{if(File.Exists(report))File.Delete(report);}
        string hello=j.Serialize(new{message=new{content="{\"reply\":\"hello\"}"},done_reason="stop"});
        var sequence=new SequenceHttp("{\"capabilities\":[\"completion\",\"vision\"]}",hello);using(var api=new Ollama(sequence)){api.PrepareVision("test",CancellationToken.None).GetAwaiter().GetResult();api.PrepareVision("test",CancellationToken.None).GetAwaiter().GetResult();check(sequence.calls==2,"vision preflight warms once then reuses five-minute check");}
        using(var api=new Ollama(new FakeHttp("{\"capabilities\":[\"completion\"]}")))reject(()=>api.PrepareVision("text-only",CancellationToken.None).GetAwaiter().GetResult(),"text-only model rejected before control countdown");
        using(var api=new Ollama(new FakeHttp("{\"capabilities\":[\"vision\"],\"remote_host\":\"remote\"}")))reject(()=>api.PrepareVision("remote",CancellationToken.None).GetAwaiter().GetResult(),"remote vision model rejected");
        var fake=new FakeHttp(j.Serialize(new{message=new{content=j.Serialize(M("walk_forward",1))},done_reason="stop",eval_count=25}));using(var api=new Ollama(fake)){api.Command("test","goal","image","",CancellationToken.None,true,true).GetAwaiter().GetResult();check(fake.request.Contains("\"num_predict\":192")&&api.Stats.outputTokens==25,"efficient motion API uses short token budget and records usage");}
        fake=new FakeHttp(j.Serialize(new{message=new{content=j.Serialize(C(4))},done_reason="stop"}));using(var api=new Ollama(fake))check(api.ReadCoordinates("test","image",CancellationToken.None).GetAwaiter().GetResult().x==4,"coordinate reading API parses structured result");
        fake=new FakeHttp(j.Serialize(new{message=new{content=j.Serialize(C(4))},done_reason="length"}));using(var api=new Ollama(fake))reject(()=>api.ReadCoordinates("test","image",CancellationToken.None).GetAwaiter().GetResult(),"truncated coordinate reply cannot change calibration");
        fake=new FakeHttp(j.Serialize(new{message=new{content="{\"completed\":false,\"evidence\":\"Tree still distant\"}"},done_reason="stop"}));using(var api=new Ollama(fake))check(api.VerifyCompletion("test","goal","image",CancellationToken.None).GetAwaiter().GetResult().Contains("NOT verified"),"completion check distinguishes stop from success");
        fake=new FakeHttp(j.Serialize(new{message=new{content="{\"completed\":true,\"evidence\":\"Target centered\"}"},done_reason="stop"}));using(var api=new Ollama(fake))check(api.VerifyCompletion("test","goal","image",CancellationToken.None).GetAwaiter().GetResult().StartsWith("Model reports"),"completion verdict explicitly attributed to model");
        fake=new FakeHttp(j.Serialize(new{message=new{content="{\"completed\":true}"},done_reason="stop"}));using(var api=new Ollama(fake))reject(()=>api.VerifyCompletion("test","goal","image",CancellationToken.None).GetAwaiter().GetResult(),"completion without evidence rejected");
        var legacy=j.Deserialize<PilotSettings>("{\"model\":\"existing\",\"millisecondsPerBlock\":310,\"pixelsPer90\":230}");check(legacy.efficientControl&&legacy.millisecondsPerBlock==310&&legacy.pixelsPer90==230,"efficiency default preserves existing calibration and model");
    }
}
