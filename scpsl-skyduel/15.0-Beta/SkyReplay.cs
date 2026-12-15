using UnityEngine;

namespace SkyDuel;

internal sealed partial class Sky
{
    private bool inReplay;
    private static Quaternion Attitude(FlightPose pose) =>
        Quaternion.Euler((float)-pose.Nose.Climb,(float)pose.Nose.Heading,(float)pose.Roll);

    // Reuse the live meshes for a short third-person shot. The camera itself
    // stays under player control. The replay stage is oriented in view space.
    internal void Replay(ReplayShot shot,int slot,Vector3 eye,Quaternion camera)
    {
        if(!inReplay)
        {
            inReplay=true;
            guide.Visible(false); pointer.Visible(false); deck.Visible(false);
            slipstream.Visible(false); thrust.Visible(false); edges.Visible(false);
            bracket.Visible(false); own.Visible(true);
            const float model=.174f;
            own.Scale(Vector3.one*(model/.127f));
            other.Scale(Vector3.one*(model/(.365f*Horizon)));
        }
        float t=Mathf.Clamp01(shot.Seconds/FinishReplay.Duration);
        Vector3 end=World(shot.FinishAxis);
        if(end.sqrMagnitude<.01f) end=Vector3.forward;
        Vector3 up=Mathf.Abs(end.normalized.y)>.98f?Vector3.forward:Vector3.up;
        var orbit=camera*Quaternion.Euler(13-6*t,52+27*t,0)*Quaternion.Inverse(Quaternion.LookRotation(end,up));
        Vector3 delta=orbit*World(shot.Other.Position-shot.Lead.Position);
        Vector3 axis=delta.sqrMagnitude>.001f?delta.normalized:camera*Vector3.right;
        // Compress long board distances to keep both aircraft readable, just
        // like the live diorama. Keep flight directions, bank and roll intact.
        float span=4.5f+3.6f*(1-Mathf.Exp(-delta.magnitude/185));
        Vector3 centerShot=eye+camera*Pt(.4f-t*.8f,.1f,11.8f-2.2f*t);
        Vector3 lead=centerShot-axis*(span*.5f), victim=centerShot+axis*(span*.5f);
        var winner=shot.Winner==slot?own:other;
        var rival=shot.Winner==slot?other:own;
        winner.Set(lead,orbit*Attitude(shot.Lead));
        rival.Set(victim,orbit*Attitude(shot.Other));
        var face=Quaternion.LookRotation((victim-eye).normalized,camera*Vector3.up);
        bracket.Set(victim,face); // keep the local fill light on the subject
        float since=shot.Contact;
        bool flight=since>=-.33f && since<0,hit=since>=0 && since<.54f;
        ring.Visible(flight || hit);
        shards.Visible(since>=0 && since<.35f);
        if(flight)
        {
            float progress=1+since/.33f;
            ring.Set(lead+axis*(span*progress),Quaternion.LookRotation(axis,camera*Vector3.up));
            ring.Scale(Vector3.one*(.34f+.55f*progress));
            ring.Tint(shot.Winner==0?"8DEFFF":"FFD078");
        }
        if(hit)
        {
            float age=since/.54f;
            var point=victim+(eye-victim).normalized*1.1f;
            ring.Set(point,face); ring.Scale(Vector3.one*(.85f+1.54f*age*(2-age)));
            ring.Tint(age<.45f?"FFF3C4":Ready);
            shards.Set(point,face); shards.Scale(Vector3.one*(.64f+.91f*age));
        }
    }
}