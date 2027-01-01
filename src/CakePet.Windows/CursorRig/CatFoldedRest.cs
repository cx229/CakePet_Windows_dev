using System.Drawing;

namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
    // A sleeping profile presents the left edge of the brow to the thigh.
    // The far eye is around the nose. In deep sleep both eyes are tucked in.
    private void CurledHead()
    {
        bool buried=pose.RestStyle=="deepCoil";
        PointF H(float x,float y)=>At(5,x,y);
        PointF Far(float x,float y)=>At(6,x,y);
        PointF Near(float x,float y)=>At(7,x,y);
        using var fine=Stroke(Detail,8);
        var c=new Contour(H(-166,76));
        if(buried)
        {
            // Round occiput, with the ear backs facing out. The neck disappears
            // into the shoulder, so leave the line open on that side.
            c.To(H(-184,49),H(-181,4),Far(-42,18));
            c.To(Far(-32,-79),Far(9,-94),Far(53,4));
            c.To(H(-6,-178),H(146,-129),H(170,-23));
            c.To(H(194,93),H(109,165),H(6,165));
            c.To(H(-78,165),H(-126,132),H(-166,76));
            Coat(c.Points,5);
            Trace(c.Points,line,0,41);
            Trace(c.Points,line,54,100);
            var ear=new Contour(Near(-62,6));
            ear.To(Near(-44,-40),Near(-3,-94),Near(21,-66));
            ear.To(Near(44,-43),Near(48,5),Near(53,23));
            g.FillPolygon(fur,ear.Points.ToArray());
            Trace(ear.Points,line,0,40);
            g.DrawBezier(fine,Far(-33,14),Far(-9,4),Far(18,3),Far(39,7));
        }
        else
        {
            c.To(H(-198,43),H(-164,-10),Far(-38,19));
            c.To(Far(-42,-80),Far(11,-95),Far(58,-3));
            c.To(H(-41,-133),H(-19,-133),Near(-58,1));
            c.To(Near(-18,-82),Near(32,-103),Near(53,19));
            c.To(H(155,-78),H(185,-20),H(171,48));
            c.To(H(159,121),H(97,157),H(4,155));
            c.To(H(-83,153),H(-145,127),H(-166,76));
            Coat(c.Points,5);
            Trace(c.Points,line,0,15);Dot(c.Points[17],4);
            Trace(c.Points,line,19,81);
            Trace(c.Points,line,94,140);
            Eye(9);
        }
        if(look.EarTag)EarTag(Near(44,8),bones[7]);
        if(look.CrownHorns)CrownHorns();
        else if(look.DragonHorns)DragonHorns();
        if(look.CloudEarring)CloudEarring();
        if(look.FireflyClip)FireflyClip();
    }

    private void FoldedSkin()
    {
        using var crease=Stroke(Detail,8);
        if(pose.RestStyle=="loaf")
        {
            // Both paws turn back under the brisket. Draw only the fold at
            // each wrist, with one unbroken silhouette across the underside.
            var back=B(2,-42,-147);
            var c=new Contour(back);
            c.To(B(2,104,-152),B(3,146,-108),B(15,47,-66));
            c.To(B(15,63,-5),B(15,36,46),B(16,27,33));
            c.To(B(16,-49,42),B(19,11,42),B(19,-56,31));
            c.To(B(18,-36,53),B(1,-167,111),B(1,-151,1));
            c.To(B(1,-137,-85),B(2,-154,-143),back);
            RestCoat(c);
            // A single short crease where the near elbow folds underneath.
            g.DrawBezier(crease,B(12,5,-4),B(12,9,17),B(13,-52,7),B(13,-25,6));
        }
        else if(pose.CurledUp)
        {
            var back=B(2,0,-123);
            var c=new Contour(back);
            c.To(B(2,162,-130),B(3,147,-86),B(3,148,65));
            c.To(B(15,97,14),B(16,78,9),B(16,-16,10));
            c.To(B(19,-19,55),B(18,-203,181),B(1,-149,-32));
            c.To(B(1,-136,-134),B(2,-139,-119),back);
            RestCoat(c);
            // The raised knee separates flank and chest, then rounds into
            // the hollow under the cheek. The paws fold below that curve.
            var knee=B(18,-18,-97-3*pose.Breath);
            g.DrawBezier(crease,B(18,-116,-16),B(18,-105,-66),B(18,-71,-94),knee);
            g.DrawBezier(crease,knee,B(18,55,-103),B(18,73,-27),B(19,-9,-35));
        }
        else
        {
            // The outer edges of both arms continue through the shoulder
            // into the back. Only the inside edges emerge below the cheeks.
            var back=B(2,0,-106);
            var c=new Contour(back);
            c.To(B(2,163,-124),B(21,40,-117),B(21,54,23));
            c.To(B(15,74,-23),B(16,37,-40),B(16,47,-7));
            c.To(B(16,60,41),B(16,-7,39),B(16,-68,26));
            c.To(B(16,-160,34),B(13,168,35),B(13,68,26));
            c.To(B(13,7,39),B(13,-61,41),B(13,-47,-7));
            c.To(B(13,-37,-40),B(12,-73,-23),B(18,-6,23));
            c.To(B(18,4,-106),B(2,-129,-122),back);
            RestCoat(c,13,16);
            g.DrawBezier(crease,B(18,-6,23),B(18,15,10),B(12,-7,-53),B(12,24,-58));
            g.DrawBezier(crease,B(21,54,23),B(21,40,10),B(15,8,-53),B(15,-24,-58));
        }
    }
}
