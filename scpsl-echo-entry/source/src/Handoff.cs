using System;
using System.Numerics;

namespace EchoEntry;

// 以看向玩家的图案表面为握持坐标原点。交换期间双方跟随同一个刚体，
// 手腕、拇指和夹爪只围绕局部铰点运动，不靠两个世界坐标的插值来假装接触。
internal sealed class Handoff
{
    internal static readonly Vector3 FinalCenter = new(0f, .006f, .392f);
    internal static readonly Vector3 FinalEuler = new(3f, -5f, -13f);
    internal const float SlashWidth = .054f, SlashHeight = .236f, SlashPitch = .088f, SlashAngle = -21f;
    private const float Depth = .056f;
    private const uint Carbon = 0x121A24, Black = 0x091019, Mid = 0x304051, Chrome = 0xB2C5C9,
        Ice = 0xDEEFF1, Ember = 0xFC4234, Warm = 0xF7A35E, Gunmetal = 0x5A6B79;
    private static readonly Vector3 AlongX = new(0, 0, -90), AlongZ = new(90, 0, 0);

    private readonly Rig card, rail, feeder, jaw, glove, thumb, sleeve;
    internal Handoff(Set set)
    {
        card = set.Group("recall-pass");
        rail = set.Group("read-head");
        feeder = set.Group("courier");
        jaw = set.Group("courier-pincer");
        glove = set.Group("right-glove");
        thumb = set.Group("thumb");
        sleeve = set.Group("sleeve");
        Badge();
        Pincer();
        Glove();
        At(0);
    }

    private void Badge()
    {
        // 冲压外框的四个圆角，前后两面各有一块独立的压铸徽章。
        card.Box(new(0, 0, .028f), new(.878f, .56f, .026f), Chrome);
        card.Box(new(0, 0, .028f), new(.94f, .498f, .025f), Chrome);
        for (int i = -1; i <= 1; i += 2)
        for (int j = -1; j <= 1; j += 2)
            card.Tube(new(i * .439f, j * .249f, .028f), new(.062f, .025f, .062f), Chrome, AlongZ);
        card.Box(new(0, 0, .028f), new(.914f, .534f, .033f), Carbon);
        card.Box(new(0, 0, .028f), new(.898f, .514f, .035f), Black);
        for (int k = 0; k < 2; k++)
        {
            int sign = k == 0 ? 1 : -1;
            float z = k * Depth;
            card.Tube(new(0, 0, z + sign * .010f), new(.42f, .006f, .42f), Gunmetal, AlongZ);
            card.Tube(new(0, 0, z + sign * .009f), new(.408f, .009f, .408f), Carbon, AlongZ);
            for (int i = -1; i <= 1; i++)
                card.Box(new(i * SlashPitch, 0, z + sign * .003f),
                    new(SlashWidth, SlashHeight, .006f), k == 0 ? Ember : Ice, new(0, 0, sign * SlashAngle));
            card.Box(new(-sign * .342f, .21f, z + sign * .011f), new(.13f, .015f, .009f), k == 0 ? Ice : Ember);
            card.Box(new(sign * .338f, .21f, z + sign * .011f), new(.132f, .01f, .009f), Gunmetal);
            card.Box(new(0, -.222f, z + sign * .012f), new(.798f, .012f, .01f), Mid);
        }
        // 镂空的 07 号位、读卡触点、反面压纹。均为有厚度的附件。
        card.Box(new(-.352f, -.122f, .010f), new(.07f, .105f, .009f), Ice);
        card.Box(new(-.352f, -.122f, .006f), new(.035f, .074f, .009f), Black);
        card.Box(new(-.267f, -.079f, .010f), new(.069f, .019f, .009f), Ice);
        card.Box(new(-.256f, -.129f, .010f), new(.019f, .1f, .009f), Ice, new(0, 0, -21));
        for (int i = 0; i < 3; i++)
        {
            card.Box(new(.329f + i * .027f, .137f, .011f), new(.013f, .056f, .009f), Warm);
            card.Box(new(.304f, .047f - .047f * i, .045f), new(.106f - .023f * i, .009f, .008f), Chrome);
        }
        rail.Box(new(0, 0, 0), new(.147f, .017f, .008f), Ember);
        rail.Box(new(.056f, 0, -.004f), new(.033f, .018f, .007f), Ice);
    }

    private void Pincer()
    {
        // 投递装置的转轴沿 Y，支座藏在左侧。前爪沿弧线脱离证件再整体后撤。
        feeder.Tube(new(-.85f, 0, 0), new(.156f, 1.35f, .156f), Carbon, AlongX);
        for (int i = -1; i <= 1; i += 2)
            feeder.Tube(new(-.22f, i * .055f, 0), new(.045f, .36f, .045f), Chrome, AlongX);
        feeder.Tube(new(-.364f, 0, 0), new(.196f, .075f, .196f), Mid, AlongX);
        feeder.Tube(new(-.31f, 0, 0), new(.159f, .024f, .159f), Warm, AlongX);
        feeder.Box(new(-.088f, 0, 0), new(.192f, .15f, .222f), Gunmetal);
        feeder.Tube(new(0, 0, 0), new(.163f, .165f, .163f), Carbon);
        feeder.Box(new(.123f, 0, .078f), new(.265f, .085f, .059f), Mid);
        feeder.Ball(new(.213f, 0, .049f), new(.117f, .09f, .067f), Black);
        feeder.Box(new(-.105f, 0, -.111f), new(.088f, .025f, .012f), Warm);
        jaw.Box(new(.084f, 0, 0), new(.195f, .101f, .079f), Mid);
        jaw.Tube(new(0, 0, -.035f), new(.105f, .045f, .105f), Chrome, AlongZ);
        jaw.Tube(new(0, 0, -.056f), new(.058f, .022f, .058f), Carbon, AlongZ);
        jaw.Box(new(.196f, 0, -.002f), new(.14f, .096f, .063f), Chrome);
        jaw.Ball(new(.212f, 0, .044f), new(.116f, .082f, .073f), Black);
        jaw.Box(new(.188f, 0, -.035f), new(.107f, .067f, .012f), Carbon);
        jaw.Box(new(.212f, 0, -.043f), new(.036f, .016f, .007f), Warm);
    }

    private void Glove()
    {
        // 手掌跨过证件的右边缘，四根手指在背面，拇指扣在正面。护腕与小臂另设关节。
        glove.Ball(new(.569f, -.148f, .077f), new(.344f, .376f, .249f), Carbon, new(0, 0, -25));
        glove.Ball(new(.594f, -.157f, -.014f), new(.256f, .246f, .132f), Mid, new(10, -17, -29));
        for (int i = 0; i < 4; i++)
        {
            float y = .046f - .083f * i;
            float x = .438f + (i == 3 ? .063f : i == 2 ? .012f : 0);
            glove.Ball(new(x, y, .095f), new(.256f, .089f, .102f), Black, new(0, 0, -8 + i * 2));
            glove.Ball(new(x + .089f, y - .023f, .061f), new(.168f, .105f, .119f), Mid, new(0, 0, -18));
            glove.Box(new(x + .093f, y - .022f, .005f), new(.096f, .057f, .041f), Gunmetal, new(0, 0, -18));
        }
        glove.Ball(new(.638f, -.241f, -.044f), new(.164f, .161f, .081f), Carbon);
        glove.Box(new(.626f, -.25f, -.078f), new(.055f, .014f, .01f), Warm, new(0, 0, -36));

        thumb.Ball(new(.004f, 0, 0), new(.195f, .152f, .135f), Carbon);
        thumb.Ball(new(-.093f, 0, -.012f), new(.216f, .119f, .103f), Black);
        thumb.Box(new(-.063f, 0, -.048f), new(.111f, .106f, .052f), Gunmetal, new(0, -7, 0));
        thumb.Box(new(-.063f, 0, -.077f), new(.075f, .084f, .02f), Carbon, new(0, -7, 0));
        thumb.Ball(new(-.177f, 0, .005f), new(.155f, .128f, .117f), Mid);
        thumb.Box(new(-.183f, 0, -.044f), new(.096f, .097f, .041f), Gunmetal, new(0, 6, 0));
        thumb.Box(new(-.183f, 0, -.064f), new(.072f, .07f, .019f), Black, new(0, 6, 0));
        thumb.Box(new(-.187f, 0, -.075f), new(.032f, .012f, .006f), Warm);

        sleeve.Tube(new(.557f, 0, 0), new(.335f, 1.055f, .335f), Carbon, AlongX);
        sleeve.Tube(new(.075f, 0, 0), new(.34f, .213f, .34f), Black, AlongX);
        sleeve.Tube(new(.013f, 0, 0), new(.359f, .055f, .359f), Mid, AlongX);
        sleeve.Tube(new(.175f, 0, 0), new(.373f, .057f, .373f), Gunmetal, AlongX);
        sleeve.Tube(new(.139f, 0, 0), new(.356f, .018f, .356f), Warm, AlongX);
        sleeve.Box(new(.078f, .027f, -.165f), new(.116f, .134f, .04f), Mid);
        sleeve.Box(new(.078f, .027f, -.187f), new(.073f, .091f, .023f), Black);
        sleeve.Box(new(.078f, .027f, -.2f), new(.017f, .064f, .008f), Warm);
        sleeve.Box(new(.52f, .033f, -.142f), new(.566f, .184f, .055f), Mid, new(7, 0, 0));
        sleeve.Box(new(.51f, .047f, -.173f), new(.448f, .042f, .016f), Black, new(7, 0, 0));
    }

    internal void At(float t)
    {
        if (t < 1.08f || t >= 10.83f || (t >= 5.94f && t < 7.40f))
        {
            card.Hide(); rail.Hide(); feeder.Hide(); jaw.Hide();
            glove.Hide(); thumb.Hide(); sleeve.Hide();
            return;
        }

        bool front = t >= 7.40f;
        Vector3 p, e;
        if (!front)
        {
            float reach = Motion.Smooth(t, 1.08f, 2.35f), wait = Motion.Smooth(t, 2.34f, 3.2f), take = Motion.Smooth(t, 3.18f, 4.56f);
            float read = Motion.Smooth(t, 4.48f, 5.31f), dip = Motion.Smooth(t, 5.3f, 5.94f);
            p = Vector3.Lerp(new(-2.31f, .076f, 1.32f), new(-.062f, -.054f, 1.074f), reach)
                + new Vector3(.045f, .019f, -.041f) * wait
                + new Vector3(.039f, -.037f, -.205f) * take
                + new Vector3(-.076f, .042f, -.032f) * read
                + new Vector3(.19f, -1.15f, .028f) * dip;
            e = Vector3.Lerp(new(18, -30, -22), new(-3, 7, -4), reach)
                + new Vector3(7, -6, -1) * wait
                + new Vector3(2, -16, 13) * take
                + new Vector3(4, 9, -2) * read
                + new Vector3(49, 16, -27) * dip;
            p.Y += .066f * (float)Math.Sin(reach * Math.PI);
        }
        else
        {
            // 翻面经过视野下缘完成。第二次举到眼前时，放大靠真实推进而不改变网格尺寸。
            float lift = Motion.Smooth(t, 7.4f, 8.44f), inspect = Motion.Smooth(t, 8.3f, 9.66f), zoom = Motion.Smooth(t, 9.79f, 10.71f);
            p = Vector3.Lerp(new(.051f, -1.2f, .98f), new(-.052f, -.064f, .861f), lift)
              + new Vector3(.052f, .038f, -.068f) * inspect;
            e = Vector3.Lerp(new(57, -14, -31), new(-4, -12, -7), lift)
              + new Vector3(8, 19, 2) * inspect;
            p = Vector3.Lerp(p, FinalCenter, zoom);
            e = Vector3.Lerp(e, FinalEuler, zoom);
        }
        Quaternion q = Motion.Turn(e);
        card.Pose(front ? p : p + Vector3.Transform(new(0, 0, Depth), q), front ? q : q * Motion.Turn(new(0, 180, 0)));
        float scan = front ? Motion.Smooth(t, 8.41f, 9.65f) : Motion.Smooth(t, 2.18f, 3.57f);
        rail.Pose(p + Vector3.Transform(new(-.324f + .648f * scan, -.222f, .004f), q), q);

        if (t < 4.19f)
        {
            float open = Motion.Smooth(t, 3.07f, 3.41f), pull = Motion.Smooth(t, 3.31f, 4.19f);
            Vector3 hinge = p + Vector3.Transform(new(-.596f - 1.45f * pull, .122f + .32f * pull, .028f + .35f * pull), q);
            Quaternion baseRot = q * Motion.Turn(new(0, 0, -12 + 22 * pull));
            feeder.Pose(hinge, baseRot);
            jaw.Pose(hinge + Vector3.Transform(new(0, 0, -.095f), baseRot), baseRot * Motion.Turn(new(0, 25 * open, 0)));
        }
        else { feeder.Hide(); jaw.Hide(); }

        if (!front && t < 1.93f) { glove.Hide(); thumb.Hide(); sleeve.Hide(); return; }
        float approach = Motion.Smooth(t, 1.93f, 2.89f), grasp = Motion.Smooth(t, 2.7f, 3.09f);
        Vector3 palm = p + Vector3.Transform(new(1.17f, -.674f, -.218f), q) * (1 - approach);
        Quaternion handRot = q * Motion.Turn(new(0, 0, (1 - approach) * -15));
        glove.Pose(palm, handRot);
        Vector3 pivot = palm + Vector3.Transform(new(.545f, -.162f, -.053f), handRot);
        thumb.Pose(pivot, handRot * Motion.Turn(new(0, -28 * (1 - grasp), -26 + (1 - grasp) * 29)));
        Vector3 wrist = palm + Vector3.Transform(new(.67f, -.25f, .03f), handRot);
        sleeve.Pose(wrist, handRot * Motion.Turn(new(0, 29 - 6 * grasp, -36 + 4 * grasp)));
    }
}
