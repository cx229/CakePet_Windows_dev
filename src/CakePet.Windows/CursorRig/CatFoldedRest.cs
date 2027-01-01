using System.Drawing;

namespace CakePet.Windows.CursorRig;

internal sealed partial class CatSurface
{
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
            g.DrawBezier(crease,B(12,6,-52),B(12,-3,-7),B(13,-65,1),B(13,-7,-1));
            g.DrawBezier(crease,B(15,-5,-47),B(15,1,-6),B(16,46,0),B(16,4,-1));
        }
        else if(pose.RestStyle=="coil")
        {
            var back=B(2,0,-123);
            var c=new Contour(back);
            c.To(B(2,147,-125),B(3,150,-62),B(3,162,73));
            c.To(B(15,89,31),B(16,97,29),B(16,-21,21));
            c.To(B(19,-19,56),B(18,-160,91),B(1,-149,-32));
            c.To(B(1,-136,-132),B(2,-128,-120),back);
            RestCoat(c);
            // The folded thigh is behind the muzzle and the tail.
            g.DrawBezier(crease,B(18,-76,-80),B(18,-63,-134),B(18,7,-151),B(18,64,-92));
        }
        else
        {
            // The outer edges of both arms continue through the shoulder
            // into the back. Only the inside edges emerge below the cheeks.
            var back=B(2,0,-159);
            var c=new Contour(back);
            c.To(B(2,152,-164),B(21,40,-131),B(21,54,23));
            c.To(B(15,74,-23),B(16,37,-40),B(16,47,-7));
            c.To(B(16,60,41),B(16,-7,39),B(16,-68,26));
            c.To(B(16,-160,34),B(13,168,35),B(13,68,26));
            c.To(B(13,7,39),B(13,-61,41),B(13,-47,-7));
            c.To(B(13,-37,-40),B(12,-73,-23),B(18,-6,23));
            c.To(B(18,4,-116),B(2,-129,-154),back);
            RestCoat(c,13,16);
            g.DrawBezier(crease,B(18,-6,23),B(18,15,10),B(12,-7,-53),B(12,24,-58));
            g.DrawBezier(crease,B(21,54,23),B(21,40,10),B(15,8,-53),B(15,-24,-58));
        }
    }
}
