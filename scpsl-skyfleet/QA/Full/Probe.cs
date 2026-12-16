using System;
using System.Linq;
using System.Collections.Generic;
using LabApi.Features.Wrappers;
using Log=LabApi.Features.Console.Logger;
using NetworkManagerUtils.Dummies;
using UnityEngine;
using MEC;
using SkyDuel;
using RainControl;
using PlayerRoles;
public sealed partial class FleetPreview {
    void Simulate()=>Timing.RunCoroutine(LoadTest());
    static void Check(bool v,string reason){if(!v)throw new Exception("probe "+reason);}
    void Input(Player p,string s){var ok=Menu(p,s,out var info);Check(ok,s+" "+info);}
    IEnumerator<float> LoadTest(){
        // An aircraft can look straight down. Check the full physical sky volume
        // against the real native map before creating any seats, including its towers.
        var obstacles=Physics.OverlapBox(new Vector3(0,AirSpace.SeatHeight,0),new Vector3(610,78,610),
            Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
        Check(obstacles.Length==0,"map intersects seat volume "+string.Join(",",obstacles.Take(5).Select(x=>x.name)));
        var sample=new WingGame(2).Jets[0];
        foreach(int yaw in new[]{0,45,90,180,270})foreach(int pitch in new[]{-89,-50,0,50,89}){
            var view=Quaternion.Euler(pitch,yaw,0);
            var offset=FlightFx.Hull(FlightFx.ChaseOffset(sample,view),view);
            var local=Quaternion.Inverse(view)*offset;
            Check(Mathf.Abs(local.x)<.001f&&local.z>=4.27f&&Mathf.Abs(local.y/local.z)<.25f,"chase framing");
        }
        Log.Info("[TEST] map clearance and chase pivot PASS");
        var actors=Enumerable.Range(0,32).Select(i=>Player.Get(DummyUtils.SpawnDummy("QA"+i))).ToArray();
        Round.KeepRoundOnOne=true;Round.IsLocked=true;Round.Start();
        for(int n=0;n<24&&!Round.IsRoundStarted;n++)yield return Timing.WaitForSeconds(.5f);
        foreach(var p in actors)p.SetRole(RoleTypeId.ClassD,RoleChangeReason.RoundStart,RoleSpawnFlags.None);
        yield return Timing.WaitForSeconds(1.4f);
        foreach(var p in actors){if(placed.Add(p))Enrol(p);}
        yield return Timing.WaitForSeconds(.5f);
        var packs=actors.ToDictionary(p=>p,p=>p.Inventory.UserInventory.Items.ToArray());
        bool Restored(Player p) {
            var items=p.Inventory.UserInventory.Items;
            return p.CurrentItem==null&&items.Count==packs[p].Length&&packs[p].All(kv=>items.TryGetValue(kv.Key,out var instance)&&ReferenceEquals(kv.Value,instance));
        }
        int BareCount()=>AdminToy.List.Count-crew.Values.Sum(c=>c.Portrait?.Count??0);
        int count=BareCount(),speakers=SpeakerToy.List.Count;
        Log.Info($"[TEST] maxPlayers={Server.MaxPlayers} cameraBanks={deckAnchors.Count}");
        Check(Server.MaxPlayers>=32&&deckAnchors.Count>=2,"configured server capacity");
        for(int p=0;p<actors.Length;p++){
            var a=actors[p];
            Input(a,"g02");
            for(int x=0;x<p;x++)Check((a.Position-actors[x].Position).magnitude>=.59f,"camera overlap");
        }
        foreach(int n in new[]{1,2,3,4,5,6,11,15,16,17,19,23,29,31,32}){
            if(n==5)Input(actors[0],"size 32");
            for(int j=0;j<n;j++)Input(actors[j],"ready");
            LockTeams();
            int expected=(n+1)/2*2;
            Check(air.Game.Size==expected&&frozen.Count==n&&frozen.Select(x=>x.Planned).Distinct().Count()==n,"auto scale "+n);
            Check(frozen.All(x=>x.FlightType==5)&&frozen.Count(x=>x.Side==0)==expected/2,"preserve cast "+n);
            Check(TryGetCastSlot(actors[n-1],out var plane,out _,out _,out _,out _) && plane=="G02","cast selected");
            Log.Info($"[SCALE] players={n},goc={frozen.Count(x=>x.Side==0)},foundation={frozen.Count(x=>x.Side==1)},ai={air.Game.Size-n},seats={air.Game.Size}");
            CancelStart("QA cancel");
            Check(crew.Values.All(x=>!x.Ready&&x.Planned<0&&x.Type==5),"preserve preference");
        }
        Input(actors[0],"ready");Input(actors[1],"ready");LockTeams();
        for(int j=0;j<15 && air.Count==0;j++)yield return Timing.WaitForOneFrame;
        Check(phase==State.Preparing&&air.Count>0,"split setup");
        CancelStart("partial transfer");
        yield return Timing.WaitForSeconds(.3f);
        Check(BareCount()==count,"partial spawn cleanup");
        yield return Timing.WaitForSeconds(5.5f);
        Check(crew.Values.All(c=>c.Portrait?.Settled==true),"32 portraits");
        Check(BareCount()==count,"lobby object accounting");
        Log.Info($"[TEST] 32 lobby displays {AdminToy.List.Count-count} private objects");
        for(int i=0;i<actors.Length;i++)Input(actors[i],codes[i%8].ToLowerInvariant());
        yield return Timing.WaitForSeconds(5.5f);
        int mixed=0;
        for(int i=0;i<actors.Length;i++){
            var c=crew[actors[i]];
            Check(c.Portrait?.Settled==true && c.Portrait.Type==i%8,"mixed model "+i);
            var peer=actors[i].ConnectionToClient;
            int observed=peer.observing.Count(id=>id.visible==Mirror.Visibility.ForceHidden);
            Check(observed==c.Portrait.Count&&c.Portrait.ActiveTile==i%8,"visibility "+i);
            Check(c.Portrait.RailCount==29+GateBadges.Icons.Sum(mark=>mark.Length),"private selection rail "+i);
            for(int k=0;k<10;k++){
                Vector3 eye=c.Player.Camera.position;
                Check(c.Portrait.Pick(eye,(c.Portrait.TileCenter(k)-eye).normalized)==k,"hitpad "+i+" "+k);
            }
            Check(LobbyHud(c,Time.realtimeSinceStartup).Contains(PilotRoster.Names[i%8]),"English roster "+i);
            mixed+=observed;
            Log.Info($"[TEST] mixed pad={i} model={i%8} observed={observed}");
        }
        Check(mixed==AdminToy.List.Count-count,"mixed display accounting");
        Log.Info($"[TEST] mixed private objects={mixed}");
        Log.Info("[TEST] Interrupted private setup released PASS");
        for(int i=0;i<actors.Length;i++){
            var p=actors[i];
            Input(p,(i%2==0?"g0":"s0")+(1+i/2%4));
            Input(p,"night");Input(p,"ready");
            Check(TryGetCastSlot(p,out var model,out int group,out int mark,out _,out _)&&group==i/6&&mark==i/2%3,"pose "+i);
        }
        for(int n=0;n<165&&phase!=State.Playing;n++)yield return Timing.WaitForSeconds(.1f);
        Check(air!=null&&air.Count==32&&air.Game.Size==32&&air.Game.Bots.All(b=>!b),"32 occupied");
        Check(actors.All(Restored),"32 empty hands, all inventories unchanged");
        Check(actors.All(p=>Mathf.Abs(p.Position.y-AirSpace.SeatHeight)<2),"32 seats in clear air");
        var g=air.Game;
        for(int i=0;i<32;i++){
            Check(air.SeatOf(actors[i])==i && g.Models[i]==4*(1-i%2)+i/2%4,"assignment "+i);
            var hint=FlightHud.Text(g,i,i,"测试",true,false,0,"",i/16);
            Check(string.Format(hint,keypad).Contains("QA"+i),"format board");
            Check(hint.Contains(PilotRoster.Short(g.Models[i])),"board pilot name");
            Input(actors[i],"board");
        }
        Log.Info($"[TEST] ALL 32 ASSIGNED types=8 toys={AdminToy.List.Count} baseline={count}");
        Input(actors[2],"skill"); Input(actors[4],"skill"); Input(actors[0],"skill");
        g.Hp[0]--;Input(actors[6],"skill");Check(g.Hp[0]==5,"restore");
        Check(g.Scan.Read(g,14,true)==3 && g.Scan.Read(g,15,true)<0,"scan audience");
        Log.Info("[TEST] Full squads, four skills, visibility and native HUD strings PASS");
        // Isolated dummies have no audio clients. Exercise the actual audio transmitter and channel ownership.
        using(var demo=new Radio()){
            demo.Play("storm",actors);
            yield return Timing.WaitForSeconds(.12f);
            Check(SpeakerToy.List.Count>speakers,"speaker");
            var radioSpeaker=SpeakerToy.List.First(t=>SpeakerToy.GetTransmitter(t.ControllerId).ValidPlayers!=null);
            var tx=SpeakerToy.GetTransmitter(radioSpeaker.ControllerId);
            Check(tx.IsPlaying && tx.ValidPlayers(actors[5]),"transmitter");
            using(var gateSound=new Radio()){
                gateSound.Play("gate",actors.Take(1));
                yield return Timing.WaitForSeconds(.08f);
                var gateTx=SpeakerToy.List.Select(t=>SpeakerToy.GetTransmitter(t.ControllerId)).Single(t=>t!=tx&&t.IsPlaying&&t.ValidPlayers!=null&&t.ValidPlayers(actors[0])&&!t.ValidPlayers(actors[1]));
                Check(tx.IsPlaying && gateTx.IsPlaying,"separate radio and gate");
                Log.Info("[TEST] Private gate audio and uninterrupted radio PASS");
            }
            demo.Play("scan",actors.Where((p,id)=>id%2==0));
            Check(tx.ValidPlayers(actors[2])&&!tx.ValidPlayers(actors[3]),"filtered transmitter");
            Log.Info("[TEST] English storm + scan, speaker filter PASS");
        }
        foreach(var p in actors){
            Input(p,"board");Check(crew[p].Page==1&&crew[p].Board,"page 2");
            Input(p,"board");Check(!crew[p].Board,"close pages");
        }
        var priv=Mirror.NetworkServer.spawned.Values.Where(id=>id.visible==Mirror.Visibility.ForceHidden && id.GetComponent<AdminToys.AdminToyBase>()!=null).ToArray();
        var firstLink=actors[0].ConnectionToClient;
        int initial=priv.Count(id=>firstLink.observing.Contains(id));
        Check(initial>100&&priv.All(id=>id.observers.Count==1),"private view bindings");
        foreach(var id in priv){
            if(id.transform.parent==null)continue;
            var anchor=id.transform.parent.GetComponent<Mirror.NetworkIdentity>();
            if(anchor!=null)Check(anchor.observers.Values.Contains(id.observers.Values.Single()),"shared parent");
        }
        var late=Player.Get(DummyUtils.SpawnDummy("QA-late"));
        Check(!priv.Any(id=>late.ConnectionToClient.observing.Contains(id)),"late received private toy");
        Mirror.NetworkServer.SetClientNotReady(firstLink);
        Mirror.NetworkServer.SetClientReady(firstLink);
        Check(!priv.Any(id=>firstLink.observing.Contains(id)),"late snapshot leaked");
        yield return Timing.WaitForSeconds(1.6f);
        Check(priv.Count(id=>firstLink.observing.Contains(id))==initial&&priv.All(id=>id.observers.Count==1),"restore observer set");
        Log.Info($"[TEST] Seat scopes, late arrival, parent closure and resync PASS private={priv.Length}");
        int first=g.Frame;
        yield return Timing.WaitForSeconds(4f);
        Check(air.Count==32 && g.Frame>first+90,"draw/tick");
        Log.Info($"[TEST] All-seat frame progression {first} -> {g.Frame}");
        for(int i=1;i<32;i++)Depart(actors[i],false);
        Check(air.Count==1&&g.Bots.Count(b=>b)==31,"31 leave");
        Input(actors[0],"leave");
        yield return Timing.WaitForSeconds(1.1f);
        Log.Info($"[TEST] state={phase} count={AdminToy.List.Count} baseline={count} speakers={SpeakerToy.List.Count}");
        Check(phase==State.Lobby && air==null && !RainPlugin.SkyActive && SpeakerToy.List.Count==speakers && BareCount()==count,"cleanup");
        Depart(actors[0],false);
        yield return Timing.WaitForSeconds(.25f);
        Check(AdminToy.List.Count==count,"all lobby displays released");
        Check(actors.All(Restored),"all 32 controls removed");
        Log.Info("[TEST] 32 empty-handed seats and cleanup PASS");
        Log.Info("[TEST] FULL SEATS PASS");
    }
}
