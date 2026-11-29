using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

internal static class WarmwarmArt
{
    private sealed class Pose
    {
        public SvgArtwork Art;
    }

    private static readonly Pose Idle = Make("nuannuan-idle.svg", "_左手2", "_右手2", "_左眼2_图像", "_右眼2_图像", null, null);
    private static readonly Pose Typing = Make("nuannuan-typing.svg", "_左手", "_右手", "_眼珠左_图像", "_眼珠右_图像", "_上眼皮左_图像", "_上眼皮右_图像");
    private static readonly Pose Mouse = Make("nuannuan-mouse.svg", "_左手", "_右手", "_眼珠左_图像", "_眼珠右_图像", "_上眼皮左_图像", "_上眼皮右_图像");
    private static readonly Pose SoloIdle = Make("nuannuan-idle.svg", "_左手2", "_右手2", "_左眼2_图像", "_右眼2_图像", null, null, true);
    private static readonly Pose SoloTyping = Make("nuannuan-typing.svg", "_左手", "_右手", "_眼珠左_图像", "_眼珠右_图像", "_上眼皮左_图像", "_上眼皮右_图像", true);
    private static readonly Pose SoloMouse = Make("nuannuan-mouse.svg", "_左手", "_右手", "_眼珠左_图像", "_眼珠右_图像", "_上眼皮左_图像", "_上眼皮右_图像", true);
    private static readonly Pose Fast = Make("nuannuan-fast.svg", "_左手", "_右手", null, null, null, null);
    private static readonly DrawingGroup FastBody = Typing.Art.Layer("_毛衣_图像");
    private static readonly DrawingGroup FastCompanion = Typing.Art.Layer("_大喵");
    private static readonly SvgArtwork Reminder = SvgArtwork.Load("nuannuan-reminder.svg", null, null, null, null, null, null, null, null, null);
    private static readonly SvgArtwork SoloReminder = SvgArtwork.Load("nuannuan-reminder.svg", new[] { "_大喵" }, null, null, null, null, null, null, null, null);
    private static readonly DrawingGroup ReminderArm = Combine(Reminder.Layer("_提醒左手掌"), Reminder.Layer("_提醒左袖"));
    private static bool activeSolo;
    private static readonly DrawingGroup SharedStars = Typing.Art.Stars;
    private static readonly SvgArtwork Daming = SvgArtwork.Load("daming.svg",
        new string[] { "_图层_10_副本_5_图像", "_图层_10_副本_4_图像", "_图层_29_副本_图像" },
        "_图层_34_副本_3_图像", "_图层_34_副本_2_图像", "_图层_4_副本_图像", null,
        null, null, null, "_星星特效_图像");
    private static readonly DrawingGroup DamingLeftHand = Daming.LeftArm;
    private static readonly DrawingGroup DamingRightHand = Daming.RightArm;
    private static readonly HandRig LeftHandRig = new HandRig(DamingLeftHand,true);
    private static readonly HandRig RightHandRig = new HandRig(DamingRightHand,false);
    private static readonly DrawingGroup DamingAboveHands = Combine(
        Daming.Layer("_图层_3_副本_图像"),
        Daming.Layer("_对称尺_3_副本_图像"),
        Daming.Layer("_图层_35_副本_图像"),
        Daming.Layer("_图层_32_副本_图像"),
        Daming.Layer("_图层_31_副本_图像"),
        Daming.Layer("_图层_30_副本_图像"),
        Daming.Layer("_图层_5_副本_图像"));
    private static readonly DrawingGroup DamingGlasses = Daming.Layer("_图层_29_副本_图像");
    private static Pose active;
    private static bool activeMouse;
    private static readonly Rect WarmwarmRect = new Rect(83, 25, 310, 320);
    private static readonly Rect DamingRect = new Rect(64, 0, 352, 318);

    public static void DrawReminder(DrawingContext dc, CatStyle style, bool foreground)
    {
        SvgArtwork art = style == CatStyle.NuannuanSolo ? SoloReminder : Reminder;
        if (!foreground) SvgArtwork.Draw(dc, art.Base, WarmwarmRect, art.ViewBox);
        else
        {
            // Only the low resting arm crosses the desk. The raised hand and expression
            // remain exactly as supplied, without using the typing/mouse eye rig.
            SvgArtwork.Draw(dc, ReminderArm, WarmwarmRect, art.ViewBox);
        }
    }

    private static DrawingGroup Combine(params Drawing[] layers)
    {
        DrawingGroup result = new DrawingGroup();
        foreach (Drawing layer in layers) if (layer != null) result.Children.Add(layer);
        result.Freeze();
        return result;
    }

    private static Pose Make(string file, string left, string right, string leftEye, string rightEye,
                             string leftLid, string rightLid, bool solo = false)
    {
        return new Pose {
            Art = SvgArtwork.Load(file, solo ? new string[] { "_键盘_图像", "_鼠标_图像", "_大喵" } : new string[] { "_键盘_图像", "_鼠标_图像" },
                left, right, leftEye, rightEye, leftLid, rightLid, "_肩膀_图像", "_星星特效_图像")
        };
    }

    public static void DrawBase(DrawingContext dc, CatStyle style, double time, double keyActivity, double mouseActivity,
                                double gazeX, double gazeY, bool fastTyping = false)
    {
        activeMouse = mouseActivity > .25 && mouseActivity > keyActivity;
        activeSolo = style == CatStyle.NuannuanSolo;
        active = style == CatStyle.Daming ? null : activeMouse ? (activeSolo ? SoloMouse : Mouse) : keyActivity > .20 ? (fastTyping ? Fast : activeSolo ? SoloTyping : Typing) : activeSolo ? SoloIdle : Idle;
        SvgArtwork art = style == CatStyle.Daming ? Daming : active.Art;
        Rect destination = style == CatStyle.Daming ? DamingRect : WarmwarmRect;
        if(active == Fast)
        {
            SvgArtwork.Draw(dc, FastBody, destination, Typing.Art.ViewBox);
            if(!activeSolo)SvgArtwork.Draw(dc, FastCompanion, destination, Typing.Art.ViewBox);
        }
        SvgArtwork.Draw(dc, art.Base, destination, art.ViewBox);
        bool activeInput = keyActivity > .20 || mouseActivity > .25;
        if (activeInput)
        {
            double pulse = .48 + .52 * (0.5 + 0.5 * Math.Sin(time * 5.4));
            dc.PushOpacity(pulse);
            SvgArtwork.Draw(dc, art.Stars ?? SharedStars, destination, art.ViewBox);
            dc.Pop();
        }
    }

    public static void DrawMenuAvatar(DrawingContext dc, CatStyle style)
    {
        SvgArtwork art = style == CatStyle.Daming ? Daming : style == CatStyle.NuannuanSolo ? SoloIdle.Art : Idle.Art;
        Rect destination = style == CatStyle.Daming ? DamingRect : WarmwarmRect;
        SvgArtwork.Draw(dc, art.Base, destination, art.ViewBox);
        if (style == CatStyle.Daming)
        {
            SvgArtwork.Draw(dc, DamingLeftHand, destination, art.ViewBox);
            SvgArtwork.Draw(dc, DamingRightHand, destination, art.ViewBox);
            SvgArtwork.Draw(dc, DamingAboveHands, destination, art.ViewBox);
            DrawEye(dc, art.LeftEye, destination, art.ViewBox, 0, 0);
            SvgArtwork.Draw(dc, DamingGlasses, destination, art.ViewBox);
            return;
        }
        SvgArtwork.Draw(dc, art.LeftArm, destination, art.ViewBox);
        DrawEye(dc, art.LeftEye, destination, art.ViewBox, 0, 0);
        DrawEye(dc, art.RightEye, destination, art.ViewBox, 0, 0);
        SvgArtwork.Draw(dc, art.Shoulder, destination, art.ViewBox);
        SvgArtwork.Draw(dc, art.RightArm, destination, art.ViewBox);
    }

    public static void DrawForeground(DrawingContext dc, CatStyle style, Point leftTarget, Point rightTarget,
                                      double keyActivity, double mouseActivity, double leftReach, double rightReach,
                                      double gazeX, double gazeY)
    {
        if (style == CatStyle.Daming)
        {
            DrawDamingForeground(dc, leftTarget, rightTarget, keyActivity, mouseActivity,
                leftReach, rightReach, gazeX, gazeY);
            return;
        }
        Pose armPose = active ?? (style == CatStyle.NuannuanSolo ? SoloIdle : Idle);
        Point leftSvg = ToSvg(leftTarget, WarmwarmRect, armPose.Art.ViewBox);
        Point rightSvg = ToSvg(rightTarget, WarmwarmRect, armPose.Art.ViewBox);
        if (armPose == Idle || armPose == SoloIdle)
        {
            SvgArtwork.Draw(dc, armPose.Art.LeftArm, WarmwarmRect, armPose.Art.ViewBox);
            DrawEye(dc, armPose.Art.LeftEye, WarmwarmRect, armPose.Art.ViewBox, gazeX, gazeY);
            DrawEye(dc, armPose.Art.RightEye, WarmwarmRect, armPose.Art.ViewBox, gazeX, gazeY);
            SvgArtwork.Draw(dc, armPose.Art.Shoulder, WarmwarmRect, armPose.Art.ViewBox);
            // The idle SVG's right hand rests over the keyboard and remains the top layer.
            SvgArtwork.Draw(dc, armPose.Art.RightArm, WarmwarmRect, armPose.Art.ViewBox);
        }
        else
        {
            if (activeMouse || leftReach > .01)
                DrawArm(dc, armPose.Art.LeftArm, WarmwarmRect, armPose.Art.ViewBox, leftSvg, true);
            else
                SvgArtwork.Draw(dc, armPose.Art.LeftArm, WarmwarmRect, armPose.Art.ViewBox);
            if (!activeMouse && rightReach > .01)
                DrawArm(dc, armPose.Art.RightArm, WarmwarmRect, armPose.Art.ViewBox, rightSvg, false);
            else
                SvgArtwork.Draw(dc, armPose.Art.RightArm, WarmwarmRect, armPose.Art.ViewBox);

            // Paint both glints below the eyes, then both lids over the eyes.
            DrawGlint(dc, armPose.Art.LeftGlint, WarmwarmRect, armPose.Art.ViewBox, gazeX, gazeY);
            DrawGlint(dc, armPose.Art.RightGlint, WarmwarmRect, armPose.Art.ViewBox, gazeX, gazeY);
            DrawEye(dc, armPose.Art.LeftEye, WarmwarmRect, armPose.Art.ViewBox, gazeX, gazeY);
            DrawEye(dc, armPose.Art.RightEye, WarmwarmRect, armPose.Art.ViewBox, gazeX, gazeY);
            SvgArtwork.Draw(dc, armPose.Art.LeftLid, WarmwarmRect, armPose.Art.ViewBox);
            SvgArtwork.Draw(dc, armPose.Art.RightLid, WarmwarmRect, armPose.Art.ViewBox);
            // The shoulder seam overlays the active sleeves and hands.
            SvgArtwork.Draw(dc, armPose.Art.Shoulder, WarmwarmRect, armPose.Art.ViewBox);
        }
    }

    private static void DrawDamingForeground(DrawingContext dc, Point leftTarget, Point rightTarget,
        double keyActivity, double mouseActivity, double leftReach, double rightReach, double gazeX, double gazeY)
    {
        bool followingMouse = mouseActivity > .25 && mouseActivity > keyActivity;
        if (followingMouse)
            DrawDamingHand(dc, DamingLeftHand, ToSvg(leftTarget, DamingRect, Daming.ViewBox), true);
        else if (leftReach > .01)
            DrawDamingHand(dc, DamingLeftHand, ToSvg(leftTarget, DamingRect, Daming.ViewBox), true);
        else
            SvgArtwork.Draw(dc, DamingLeftHand, DamingRect, Daming.ViewBox);

        if (!followingMouse && rightReach > .01)
            DrawDamingHand(dc, DamingRightHand, ToSvg(rightTarget, DamingRect, Daming.ViewBox), false);
        else
            SvgArtwork.Draw(dc, DamingRightHand, DamingRect, Daming.ViewBox);

        // Repaint every non-body character layer above the reaching arms. The body
        // stays behind them so the hands remain visually attached at the shoulders.
        SvgArtwork.Draw(dc, DamingAboveHands, DamingRect, Daming.ViewBox);
        DrawEye(dc, Daming.LeftEye, DamingRect, Daming.ViewBox, gazeX * 2.8, gazeY * 2.5);
        SvgArtwork.Draw(dc, DamingGlasses, DamingRect, Daming.ViewBox);
    }

    // Preserve the original shoulder and rounded paw contours. Only the middle
    // length band extends; both end bands are translated/rotated at unit scale.
    private sealed class HandRig
    {
        internal readonly Point Shoulder;
        internal readonly Vector Axis, Normal;
        internal readonly double Length, RootLength, TipLength;
        private readonly List<Point[]> contours=new List<Point[]>();
        private readonly Brush fill;
        private Point lastTarget=new Point(double.NaN,double.NaN);
        private Geometry lastGeometry;
        internal HandRig(DrawingGroup hand,bool viewerLeft)
        {
            Rect b=hand.Bounds;
            Shoulder=new Point(viewerLeft?b.Right-1:b.Left+1,b.Top);
            Point tip=new Point(viewerLeft?b.Left+b.Width*.14:b.Right-b.Width*.14,b.Bottom-b.Height*.15);
            Axis=tip-Shoulder;Axis.Normalize();Normal=new Vector(-Axis.Y,Axis.X);
            GeometryDrawing drawing=FindShape(hand);
            if(drawing==null)throw new InvalidOperationException("大喵手臂缺少矢量轮廓。");
            fill=drawing.Brush;
            PathGeometry flat=drawing.Geometry.GetFlattenedPathGeometry(.06,ToleranceType.Absolute);
            double length=0;
            foreach(PathFigure figure in flat.Figures)
            {
                var points=new List<Point>();points.Add(figure.StartPoint);
                foreach(PathSegment segment in figure.Segments)
                {
                    var poly=segment as PolyLineSegment;
                    if(poly!=null)foreach(Point point in poly.Points)points.Add(point);
                    var line=segment as LineSegment;if(line!=null)points.Add(line.Point);
                }
                foreach(Point point in points)length=Math.Max(length,Vector.Multiply(point-Shoulder,Axis));
                contours.Add(points.ToArray());
            }
            Length=length;RootLength=Math.Min(8,Length*.22);TipLength=Math.Min(10,Length*.28);
        }
        private static GeometryDrawing FindShape(Drawing drawing)
        {
            var shape=drawing as GeometryDrawing;if(shape!=null)return shape;
            var group=drawing as DrawingGroup;
            if(group!=null)foreach(Drawing child in group.Children){var found=FindShape(child);if(found!=null)return found;}
            return null;
        }
        internal Point Map(Point point,Point target)
        {
            Vector direction=target-Shoulder;
            double desired=Math.Max(RootLength+TipLength+2,Math.Min(Length*2.4,direction.Length));
            if(direction.Length<.01)direction=Axis;else direction.Normalize();
            Vector normal=new Vector(-direction.Y,direction.X),relative=point-Shoulder;
            double along=Vector.Multiply(relative,Axis),across=Vector.Multiply(relative,Normal);
            double middle=Length-RootLength-TipLength,extra=desired-Length;
            double mapped=along;
            if(along>=Length-TipLength)mapped+=extra;
            else if(along>RootLength)mapped+=extra*(along-RootLength)/middle;
            return Shoulder+direction*mapped+normal*across;
        }
        internal void Draw(DrawingContext dc,Point target)
        {
            if(lastGeometry==null || (lastTarget-target).LengthSquared>.0025)
            {
                var geometry=new StreamGeometry();
                using(var context=geometry.Open())foreach(Point[] contour in contours)
                {
                    if(contour.Length==0)continue;
                    context.BeginFigure(Map(contour[0],target),true,true);
                    for(int i=1;i<contour.Length;i++)context.LineTo(Map(contour[i],target),true,false);
                }
                geometry.Freeze();lastGeometry=geometry;lastTarget=target;
            }
            dc.DrawGeometry(fill,null,lastGeometry);
        }
    }
    private static void DrawDamingHand(DrawingContext dc,DrawingGroup hand,Point target,bool viewerLeft)
    {
        if(hand==null)return;
        Rect destination=DamingRect,viewBox=Daming.ViewBox;
        dc.PushTransform(new MatrixTransform(new Matrix(destination.Width/viewBox.Width,0,0,destination.Height/viewBox.Height,
            destination.X-viewBox.X*destination.Width/viewBox.Width,destination.Y-viewBox.Y*destination.Height/viewBox.Height)));
        (viewerLeft?LeftHandRig:RightHandRig).Draw(dc,target);
        dc.Pop();
    }

    private static Point ToSvg(Point point, Rect destination, Rect viewBox)
    {
        return new Point(viewBox.X + (point.X - destination.X) * viewBox.Width / destination.Width,
            viewBox.Y + (point.Y - destination.Y) * viewBox.Height / destination.Height);
    }

    private static void DrawArm(DrawingContext dc, DrawingGroup arm, Rect destination, Rect viewBox,
                                Point target, bool left)
    {
        if (arm == null) return;
        Rect bounds = arm.Bounds;
        Point shoulder = new Point(left ? bounds.Right - 2 : bounds.Left + 2, bounds.Top + 4);
        DrawingGroup hand = left ? active.Art.LeftHand : active.Art.RightHand;
        Rect handBounds = hand == null ? bounds : hand.Bounds;
        Point wrist = new Point(handBounds.X + handBounds.Width * .5, handBounds.Y + handBounds.Height * .5);
        Vector original = wrist - shoulder, desired = target - shoulder;
        if (original.Length < 1 || desired.Length < 1)
        { SvgArtwork.Draw(dc, arm, destination, viewBox); return; }
        double angle = Math.Atan2(original.X * desired.Y - original.Y * desired.X,
                                  original.X * desired.X + original.Y * desired.Y) * 180 / Math.PI;
        double radians = angle * Math.PI / 180;
        double ratio = Math.Max(.78, Math.Min(1.22, desired.Length / original.Length));
        double m11 = ratio * Math.Cos(radians), m12 = ratio * Math.Sin(radians);
        double m21 = -ratio * Math.Sin(radians), m22 = ratio * Math.Cos(radians);
        MatrixTransform pose = new MatrixTransform(new Matrix(m11, m12, m21, m22,
            shoulder.X - shoulder.X * m11 - shoulder.Y * m21,
            shoulder.Y - shoulder.X * m12 - shoulder.Y * m22));
        MatrixTransform fit = new MatrixTransform(new Matrix(destination.Width / viewBox.Width, 0, 0,
            destination.Height / viewBox.Height, destination.X - viewBox.X * destination.Width / viewBox.Width,
            destination.Y - viewBox.Y * destination.Height / viewBox.Height));
        dc.PushTransform(fit);
        dc.PushTransform(pose);
        dc.DrawDrawing(arm);
        dc.Pop();
        dc.Pop();
    }

    private static void DrawEye(DrawingContext dc, DrawingGroup eye, Rect destination, Rect viewBox, double gx, double gy)
    {
        if (eye == null) return;
        TransformGroup look = new TransformGroup();
        look.Children.Add(new TranslateTransform(gx * 1.1, gy * 1.0));
        MatrixTransform fit = new MatrixTransform(new Matrix(destination.Width / viewBox.Width, 0, 0,
            destination.Height / viewBox.Height, destination.X - viewBox.X * destination.Width / viewBox.Width,
            destination.Y - viewBox.Y * destination.Height / viewBox.Height));
        dc.PushTransform(fit); dc.PushTransform(look); dc.DrawDrawing(eye); dc.Pop(); dc.Pop();
    }

    private static void DrawGlint(DrawingContext dc, Point center, Rect destination, Rect viewBox, double gx, double gy)
    {
        if (center == new Point()) return;
        MatrixTransform fit = new MatrixTransform(new Matrix(destination.Width / viewBox.Width, 0, 0,
            destination.Height / viewBox.Height, destination.X - viewBox.X * destination.Width / viewBox.Width,
            destination.Y - viewBox.Y * destination.Height / viewBox.Height));
        dc.PushTransform(fit);
        dc.DrawEllipse(Brushes.White, null, new Point(center.X + gx * 1.8, center.Y + gy * 1.5), 3.73, 3.73);
        dc.Pop();
    }

}
