using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using LabApi.Features.Wrappers;
using Log = LabApi.Features.Console.Logger;

namespace SkyDuel;

public sealed partial class DuelPlugin
{
    private ServerKeys? nativeKeys;

    private void RegisterKeys()
    {
        if(nativeKeys!=null) return;
        try
        {
            var registered=new ServerKeys();
            registered.Install(PressKey);
            nativeKeys=registered;
            keys=new PilotKeys(registered.FirstId);
        }
        catch(Exception ex)
        {
            Log.Error("[SkyDuel] 无法注册 15.0 服务器按键，仍可用 .skyduel 命令。"+ex.GetBaseException().Message);
        }
    }
    private void RemoveKeys()
    {
        var keys=nativeKeys;
        nativeKeys=null;
        keys?.Dispose();
    }

    // Resolve the dedicated server's own types. Never load a second copy of
    // the game assembly into Unity or bind to an older Assembly-CSharp build.
    private sealed class ServerKeys : IDisposable
    {
        private const string Prefix="UserSettings.ServerSpecific.";
        private const BindingFlags Shared=BindingFlags.Public|BindingFlags.Static;
        private readonly Type keyType,baseType;
        private readonly PropertyInfo settings,id,pressed;
        private readonly MethodInfo send,getPlayer;
        private readonly EventInfo received;
        private readonly Delegate callback;
        private readonly ConstructorInfo constructor;
        private readonly object[] owned=new object[6];
        private int firstId=17810;
        internal int FirstId=>firstId;
        private Action<Player,int,bool>? dispatch;

        internal ServerKeys()
        {
            Assembly game=AppDomain.CurrentDomain.GetAssemblies()
                .SingleOrDefault(a=>a.GetName().Name=="Northwood.SCPSL")
                ?? throw new InvalidOperationException("未加载 Northwood.SCPSL。");
            Type sync=game.GetType(Prefix+"ServerSpecificSettingsSync",true)!;
            Type hub=game.GetType("ReferenceHub",true)!;
            baseType=game.GetType(Prefix+"ServerSpecificSettingBase",true)!;
            keyType=game.GetType(Prefix+"SSKeybindSetting",true)!;
            settings=sync.GetProperty("DefinedSettings",Shared)
                ?? throw new MissingMemberException(sync.FullName,"DefinedSettings");
            if(settings.PropertyType!=baseType.MakeArrayType() || settings.GetGetMethod()==null ||
               settings.GetSetMethod()==null || !baseType.IsAssignableFrom(keyType))
                throw new NotSupportedException("DefinedSettings 的类型或访问方式已变更。");
            id=baseType.GetProperty("SettingId") ?? throw new MissingMemberException(baseType.FullName,"SettingId");
            pressed=keyType.GetProperty("SyncIsPressed") ?? throw new MissingMemberException(keyType.FullName,"SyncIsPressed");
            if(id.PropertyType!=typeof(int) || pressed.PropertyType!=typeof(bool))
                throw new NotSupportedException("SettingId 或 SyncIsPressed 类型已变更。");
            send=sync.GetMethod("SendToAll",Shared,null,Type.EmptyTypes,null)
                ?? throw new MissingMethodException(sync.FullName,"SendToAll()");
            getPlayer=typeof(Player).GetMethod("Get",Shared,null,new[]{hub},null)
                ?? throw new MissingMethodException(typeof(Player).FullName,"Get(ReferenceHub)");
            received=sync.GetEvent("ServerOnSettingValueReceived",Shared)
                ?? throw new MissingMemberException(sync.FullName,"ServerOnSettingValueReceived");
            Type handler=received.EventHandlerType!;
            var invoke=handler.GetMethod("Invoke")!;
            if(invoke.ReturnType!=typeof(void) || !invoke.GetParameters().Select(p=>p.ParameterType)
                .SequenceEqual(new[]{hub,baseType}) || received.GetRemoveMethod()==null)
                throw new NotSupportedException("ServerOnSettingValueReceived 的签名已变更。");
            // Delegate binding supports contravariance for the two reference
            // parameters. Keep this exact instance so unload can unsubscribe.
            Action<object,object> route=Receive;
            callback=Delegate.CreateDelegate(handler,this,route.Method);
            constructor=keyType.GetConstructors().FirstOrDefault(c=>
            {
                var p=c.GetParameters();
                return p.Length>=6 && (p[0].ParameterType==typeof(int?) || p[0].ParameterType==typeof(int)) &&
                    p[1].ParameterType==typeof(string) && p[2].ParameterType.IsEnum &&
                    p[2].ParameterType.FullName=="UnityEngine.KeyCode" && p[3].ParameterType==typeof(bool) &&
                    p[4].ParameterType==typeof(bool) && p[5].ParameterType==typeof(string) &&
                    p.Skip(6).All(x=>x.HasDefaultValue);
            }) ?? throw new MissingMethodException(keyType.FullName,".ctor(id,label,key,preventGui,allowSpectator,hint,...)");
        }

        private object Make(int index,string key,string label,string hint)
        {
            var p=constructor.GetParameters();
            object[] args={firstId+index,"SkyDuel · "+label,Enum.Parse(p[2].ParameterType,key),true,false,hint};
            var result=constructor.Invoke(args.Concat(p.Skip(6).Select(x=>x.DefaultValue)).ToArray());
            if((int)id.GetValue(result)! != firstId+index)
                throw new InvalidOperationException("服务器未保留按键编号。");
            return result;
        }
        private Array Read()=>(Array?)settings.GetValue(null) ?? Array.CreateInstance(baseType,0);
        private void Write(object[] values)
        {
            var typed=Array.CreateInstance(baseType,values.Length);
            Array.Copy(values,typed,values.Length);
            settings.SetValue(null,typed);
        }
        internal void Install(Action<Player,int,bool> press)
        {
            var existing=Read().Cast<object>().ToArray();
            var used=new HashSet<int>(existing.Where(x=>x!=null).Select(x=>(int)id.GetValue(x)!));
            while(Enumerable.Range(firstId,owned.Length).Any(used.Contains)) firstId+=owned.Length;
            owned[0]=Make(0,"J","翻滚 / 自由之鸟","冲刺并短暂闪避，机库选自由之鸟");
            owned[1]=Make(1,"K","盘旋 / 女武神","减速盘旋，机库选女武神");
            owned[2]=Make(2,"Mouse0","释放脉冲","按住至充满，或变绿时按下");
            owned[3]=Make(3,"V","切换视角 / 双人","座舱和跟拍切换，机库邀请或接受");
            owned[4]=Make(4,"Backspace","离开","离开对局或取消邀请");
            owned[5]=Make(5,"L","亮度 / 难度","机库切换电脑难度，对局中调节亮度");
            try
            {
                Write(existing.Concat(owned).ToArray());
                received.AddEventHandler(null,callback);
                send.Invoke(null,null);
                dispatch=press;
            }
            catch { Dispose(); throw; }
        }
        private void Receive(object hub,object setting)
        {
            var press=dispatch;
            if(press==null || hub==null || !keyType.IsInstanceOfType(setting)) return;
            try
            {
                int index=(int)id.GetValue(setting)!-firstId;
                if((uint)index>=owned.Length) return;
                if(getPlayer.Invoke(null,new[]{hub}) is Player p && !p.IsDestroyed) press(p,index,(bool)pressed.GetValue(setting)!);
            }
            catch(Exception ex) { Log.Error("[SkyDuel] 按键处理失败。"+ex.GetBaseException().Message); }
        }
        public void Dispose()
        {
            dispatch=null;
            try { received.RemoveEventHandler(null,callback); }
            catch(Exception ex) { Log.Error("[SkyDuel] 按键事件清理失败。"+ex.GetBaseException().Message); }
            try
            {
                // Keep other plugins' changes made since we attached.
                var current=Read();
                var keep=current.Cast<object>().Where(x=>!owned.Any(k=>ReferenceEquals(k,x))).ToArray();
                if(keep.Length==current.Length) return;
                Write(keep);
                send.Invoke(null,null);
            }
            catch(Exception ex) { Log.Error("[SkyDuel] 按键设置清理失败。"+ex.GetBaseException().Message); }
        }
    }
}
