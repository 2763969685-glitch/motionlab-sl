// Adapted from the supplied GOC-09 plain09 local-space armor plates.
// Stored with the plugin so the 15.0 wearable assembly is not needed.
using UnityEngine;
namespace SkyDuel;
internal sealed partial class PilotStand {
    void Suit(){
        Head.Plate(new Vector3(0.0f,-0.008f,-0.029f),new Vector3(0.177f,0.158f,0.13f),top,new Quaternion(-0.19936793f,0.0f,0.0f,0.9799247f));
        Head.Plate(new Vector3(-0.02713386f,0.03795845f,0.04642883f),new Vector3(0.135f,0.094f,0.111f),top,new Quaternion(-0.15146236f,-0.21766143f,-0.08974295f,0.96001503f));
        Head.Plate(new Vector3(0.02713386f,0.03795845f,0.04642883f),new Vector3(0.135f,0.094f,0.111f),top,new Quaternion(-0.15146236f,0.21766143f,0.08974295f,0.96001503f));
        Head.Plate(new Vector3(-0.04107534f,-0.00614372f,0.05851372f),new Vector3(0.135f,0.061f,0.084f),rubber,new Quaternion(0.08474762f,-0.23255703f,-0.0203461f,0.96866976f));
        Head.Plate(new Vector3(0.04107534f,-0.00614372f,0.05851372f),new Vector3(0.135f,0.061f,0.084f),rubber,new Quaternion(0.08474762f,0.23255703f,0.0203461f,0.96866976f));
        Head.Plate(new Vector3(-0.04464951f,-0.06847481f,0.04453129f),new Vector3(0.1365364f,0.0970424f,0.0665756f),shell,new Quaternion(0.19344588f,-0.23706524f,-0.04823149f,0.95081675f));
        Head.Plate(new Vector3(0.04464951f,-0.06847481f,0.04453129f),new Vector3(0.1365364f,0.0970424f,0.0665756f),shell,new Quaternion(0.19344588f,0.23706524f,0.04823149f,0.95081675f));
        Head.Plate(new Vector3(-0.105f,-0.002f,-0.013f),new Vector3(0.032f,0.078f,0.093f),hinge,new Quaternion(-0.2339517f,-0.01933616f,0.03155375f,0.97154366f));
        Head.Plate(new Vector3(0.105f,-0.002f,-0.013f),new Vector3(0.032f,0.078f,0.093f),hinge,new Quaternion(-0.2339517f,0.01933616f,-0.03155375f,0.97154366f));
        Head.Plate(new Vector3(-0.05633494f,-0.01455361f,0.09757043f),new Vector3(0.129f,0.046f,0.005f),glass,new Quaternion(0.08474762f,-0.23255703f,-0.0203461f,0.96866976f));
        Head.Plate(new Vector3(-0.04966088f,-0.01474398f,0.10440884f),new Vector3(0.113f,0.005f,0.003f),trim,new Quaternion(0.08474762f,-0.23255703f,-0.0203461f,0.96866976f));
        Head.Plate(new Vector3(-0.04296103f,-0.0032783f,0.10989696f),new Vector3(0.028f,0.004f,0.003f),trim,new Quaternion(0.12756454f,-0.2121137f,-0.20480319f,0.94699035f));
        Head.Plate(new Vector3(-0.04815292f,-0.02754298f,0.10293223f),new Vector3(0.03f,0.004f,0.003f),trim,new Quaternion(0.03668187f,-0.24478434f,0.17318404f,0.95327979f));
        Head.Plate(new Vector3(0.05633494f,-0.01455361f,0.09757043f),new Vector3(0.129f,0.046f,0.005f),glass,new Quaternion(0.08474762f,0.23255703f,0.0203461f,0.96866976f));
        Head.Plate(new Vector3(0.04966088f,-0.01474398f,0.10440884f),new Vector3(0.113f,0.005f,0.003f),trim,new Quaternion(0.08474762f,0.23255703f,0.0203461f,0.96866976f));
        Head.Plate(new Vector3(0.04296103f,-0.0032783f,0.10989696f),new Vector3(0.028f,0.004f,0.003f),trim,new Quaternion(0.12756454f,0.2121137f,0.20480319f,0.94699035f));
        Head.Plate(new Vector3(0.04815292f,-0.02754298f,0.10293223f),new Vector3(0.03f,0.004f,0.003f),trim,new Quaternion(0.03668187f,0.24478434f,-0.17318404f,0.95327979f));
        Chest.Plate(new Vector3(0.0f,-0.074f,-0.009f),new Vector3(0.297f,0.262f,0.193f),lining,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        Chest.Plate(new Vector3(-0.0747136f,0.0156484f,0.1332694f),new Vector3(0.185f,0.152f,0.059f),top,new Quaternion(0.2040918f,-0.1866394f,-0.0396714f,0.9601763f));
        Chest.Plate(new Vector3(-0.061743f,-0.1029016f,0.0863752f),new Vector3(0.153f,0.113f,0.054f),trim,new Quaternion(0.1876139f,-0.1788873f,-0.0347722f,0.9651897f));
        Chest.Plate(new Vector3(-0.02616f,-0.0094313f,0.1807531f),new Vector3(0.06f,0.014f,0.006f),trim,new Quaternion(0.2384364f,-0.1401278f,-0.2384364f,0.930946f));
        Chest.Plate(new Vector3(0.0747136f,0.0156484f,0.1332694f),new Vector3(0.185f,0.152f,0.059f),top,new Quaternion(0.2040918f,0.1866394f,0.0396714f,0.9601763f));
        Chest.Plate(new Vector3(0.061743f,-0.1029016f,0.0863752f),new Vector3(0.153f,0.113f,0.054f),trim,new Quaternion(0.1876139f,0.1788873f,0.0347722f,0.9651897f));
        Chest.Plate(new Vector3(0.02616f,-0.0094313f,0.1807531f),new Vector3(0.06f,0.014f,0.006f),trim,new Quaternion(0.2384364f,0.1401278f,0.2384364f,0.930946f));
        Hips.Plate(new Vector3(0.0f,0.107f,0.0f),new Vector3(0.305f,0.173f,0.204f),lining,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        ArmL.Plate(new Vector3(-0.012f,0.147f,0.0f),new Vector3(0.138f,0.138f,0.138f),trim,new Quaternion(0.0f,0.0f,0.190809f,0.9816272f));
        ArmL.Plate(new Vector3(-0.002f,-0.014f,0.0f),new Vector3(0.104f,0.22f,0.106f),lining,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        ForeL.Plate(new Vector3(0.0f,0.025f,0.0f),new Vector3(0.107f,0.142f,0.11f),top,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        ForeL.Plate(new Vector3(0.0f,-0.078f,0.0f),new Vector3(0.107f,0.064f,0.11f),trim,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        ForeL.Plate(new Vector3(0.0f,-0.167f,0.009f),new Vector3(0.113f,0.128f,0.121f),rubber,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        ThighL.Plate(new Vector3(0.018f,0.003f,0.0f),new Vector3(0.162f,0.305f,0.164f),shell,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        ShinL.Plate(new Vector3(0.02f,0.03f,0.002f),new Vector3(0.135f,0.292f,0.134f),top,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        ShinL.Plate(new Vector3(0.02f,0.168f,0.071f),new Vector3(0.115f,0.091f,0.035f),rubber,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        FootL.Plate(new Vector3(0.02f,-0.029f,0.046f),new Vector3(0.146f,0.111f,0.25f),rubber,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        ArmR.Plate(new Vector3(0.012f,0.147f,0.0f),new Vector3(0.138f,0.138f,0.138f),trim,new Quaternion(0.0f,0.0f,-0.190809f,0.9816272f));
        ArmR.Plate(new Vector3(0.002f,-0.014f,0.0f),new Vector3(0.104f,0.22f,0.106f),lining,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        ForeR.Plate(new Vector3(0.0f,0.025f,0.0f),new Vector3(0.107f,0.142f,0.11f),top,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        ForeR.Plate(new Vector3(0.0f,-0.078f,0.0f),new Vector3(0.107f,0.064f,0.11f),trim,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        ForeR.Plate(new Vector3(0.0f,-0.167f,0.009f),new Vector3(0.113f,0.128f,0.121f),rubber,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        ThighR.Plate(new Vector3(-0.018f,0.003f,0.0f),new Vector3(0.162f,0.305f,0.164f),shell,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        ShinR.Plate(new Vector3(-0.02f,0.03f,0.002f),new Vector3(0.135f,0.292f,0.134f),top,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        ShinR.Plate(new Vector3(-0.02f,0.168f,0.071f),new Vector3(0.115f,0.091f,0.035f),rubber,new Quaternion(0.0f,0.0f,0.0f,1.0f));
        FootR.Plate(new Vector3(-0.02f,-0.029f,0.046f),new Vector3(0.146f,0.111f,0.25f),rubber,new Quaternion(0.0f,0.0f,0.0f,1.0f));
    }
}
