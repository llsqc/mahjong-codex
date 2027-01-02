using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace MahjongCodex.Desktop.Practice;

// Draw a 50 × 71 tile once per face. All marks are local WPF geometry.
internal sealed class TileArt
{
    private readonly Dictionary<string, DrawingGroup> cache = [];
    private static readonly Brush Navy = Ink.Paint("#142D44"), Red = Ink.Paint("#CE262B"),
        Green = Ink.Paint("#006859"), Blue = Ink.Paint("#16497D"), Gold = Ink.Paint("#CF9441"),
        Ivory = Ink.Paint("#FFFEF6"), Edge = Ink.Paint("#BCAD90"), Dark = Ink.Paint("#13292C"),
        Light = Ink.Paint("#80C1AA");
    private readonly Brush Enamel = new LinearGradientBrush(
        Color.FromRgb(255,255,253), Color.FromRgb(247,239,215), 75);

    public void Draw(DrawingContext dc, string code, double x, double y, double scale)
    {
        if (code is not ([>= '0' and <= '9', 'm' or 's' or 'p'] or [>= '1' and <= '7','z'])) code = "?";
        if (!cache.TryGetValue(code, out var face))
        {
            face = new DrawingGroup();
            using (var ink = face.Open()) DrawFace(ink, code);
            face.Freeze();
            cache.Add(code, face);
        }
        dc.PushTransform(new MatrixTransform(scale, 0, 0, scale, x, y));
        dc.DrawDrawing(face);
        dc.Pop();
    }

    private void DrawFace(DrawingContext dc, string code)
    {
        dc.DrawRoundedRectangle(Dark, null, new Rect(0, 5, 50, 67), 6, 6);
        dc.DrawRoundedRectangle(Edge, null, new Rect(0, 1, 50, 69), 5, 5);
        dc.DrawRoundedRectangle(Enamel, new Pen(Ivory, 1), new Rect(.5, .5, 49, 64), 5, 5);
        if (code == "?") { Character(dc, '?', 33, 21, 31, Navy); return; }
        int n = code[0] - '0';
        bool aka = n == 0;
        if (aka) n = 5;
        switch (code[1])
        {
            case 'm':
                Character(dc, "〇一二三四五六七八九"[n], 17, 34, 24, aka ? Red : Navy);
                Character(dc, '萬', 46, 32, 29, Red);
                break;
            case 'z' when n == 5:
                dc.DrawRoundedRectangle(null, new Pen(Blue, 2.3), new Rect(8, 9, 34, 47), 2, 2);
                dc.DrawRectangle(null, new Pen(Blue, .85), new Rect(11, 12, 28, 41));
                break;
            case 'z':
                Character(dc, " 東南西北白發中"[n], 32.5, 39, 45, n == 6 ? Green : n == 7 ? Red : Navy);
                break;
            case 'p' when n == 1:
                Pip(dc, 25, 32.5, 20, Blue);
                Pip(dc, 25, 32.5, 12, Green);
                Pip(dc, 25, 32.5, 6.8, Red);
                break;
            case 'p' when n == 7:
                for (int i = 0; i < 3; i++) Pip(dc, 11 + i * 14, 11 + i * 8, 6.6, Red);
                foreach (int x in new[] { 13, 37 })
                foreach (int y in new[] { 40, 54 }) Pip(dc, x, y, 6.6, Green);
                break;
            case 'p' when n == 8:
                foreach (int x in new[] { 14, 36 })
                for (int i = 0; i < 4; i++) Pip(dc, x, 11 + i * 14.3, 6.6, Blue);
                break;
            case 's' when n == 1: Bird(dc); break;
            case 's' when n == 3:
                Stick(dc, 25, 17, 1.3, Green, 0);
                Stick(dc, 13, 46, 1.3, Green, 0);
                Stick(dc, 37, 46, 1.3, Green, 0);
                break;
            default:
                bool circles = code[1] == 'p';
                foreach (var (x, y) in Layout(n))
                {
                    var color = aka ? Red : ColorFor(n, x, y, circles);
                    if (circles) Pip(dc, 25+x*13.6, 32.5+y*18, n <= 2 ? 10 : n <= 5 ? 8.3 : 6.3, color);
                    else Stick(dc, 25+x*13, 32.5+y*18, n<=4 ? 1.13 : .93, color,
                        n==8 && x!=0 ? Math.Sign(x)*Math.Sign(y)*-23 : 0);
                }
                break;
        }
        if (aka) dc.DrawEllipse(Red, null, new Point(4.3, 4.3), 2.3, 2.3);
    }

    private static void Character(DrawingContext dc, char character, double center, double width, double height, Brush brush)
    {
        // Normalize actual ink bounds so Windows font fallback cannot clip the ideograph.
        var glyph = new FormattedText(character.ToString(), CultureInfo.GetCultureInfo("zh-CN"),
            FlowDirection.LeftToRight, new Typeface(new FontFamily("KaiTi, SimSun, Microsoft YaHei"),
                FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), 64, brush, 1).BuildGeometry(new Point());
        var b = glyph.Bounds;
        if (b.IsEmpty || b.Height <= 0 || b.Width <= 0) return;
        double sx = width / b.Width, sy = Math.Min(height / b.Height, sx*1.28);
        dc.PushTransform(new MatrixTransform(sx, 0, 0, sy, 25 - (b.X+b.Width/2)*sx, center - (b.Y+b.Height/2)*sy));
        dc.DrawGeometry(brush, null, glyph);
        dc.Pop();
    }

    private static (int x,int y)[] Layout(int n) => n switch
    {
        2 => [(0,-1),(0,1)],
        3 => [(-1,-1),(0,0),(1,1)],
        4 => [(-1,-1),(1,-1),(-1,1),(1,1)],
        5 => [(-1,-1),(1,-1),(0,0),(-1,1),(1,1)],
        6 => [(-1,-1),(1,-1),(-1,0),(1,0),(-1,1),(1,1)],
        7 => [(-1,-1),(0,-1),(1,-1),(-1,0),(1,0),(-1,1),(1,1)],
        8 => [(-1,-1),(0,-1),(1,-1),(-1,0),(1,0),(-1,1),(0,1),(1,1)],
        _ => [(-1,-1),(0,-1),(1,-1),(-1,0),(0,0),(1,0),(-1,1),(0,1),(1,1)]
    };

    private static Brush ColorFor(int n, int x, int y, bool circles) => n switch
    {
        2 => circles ? Blue : Green,
        3 => !circles ? Green : y<0 ? Blue : y==0 ? Red : Green,
        4 => circles && x==y ? Blue : Green,
        5 => x==0 ? Red : circles ? Blue : Green,
        6 => circles ? y==-1 ? Green : Red : Green,
        7 => y==-1 ? Red : Green,
        8 => circles ? Blue : Green,
        _ => y==0 ? Red : circles && y==1 ? Blue : Green
    };

    private static void Pip(DrawingContext dc, double x, double y, double r, Brush color)
    {
        Point c = new(x,y);
        dc.DrawEllipse(color,null,c,r,r);
        dc.DrawEllipse(null,new Pen(Ivory,r*.12),c,r*.54,r*.54);
        for (int i=0;i<8;i++)
        {
            double a = i*Math.PI/4;
            dc.DrawEllipse(Ivory,null,new Point(x+Math.Cos(a)*r*.77,y+Math.Sin(a)*r*.77),r*.085,r*.085);
        }
        dc.DrawEllipse(Ivory,null,c,r*.17,r*.17);
    }

    private static void Stick(DrawingContext dc,double x,double y,double size,Brush color,int angle)
    {
        dc.PushTransform(new TranslateTransform(x,y));
        dc.PushTransform(new RotateTransform(angle));
        dc.PushTransform(new ScaleTransform(size,size));
        dc.DrawRoundedRectangle(color,null,new Rect(-3,-8,6,16),1.8,1.8);
        dc.DrawRectangle(Ivory,null,new Rect(-1.4,-6,.9,12));
        foreach(int joint in new[]{-6,0,6})
            dc.DrawRoundedRectangle(color,null,new Rect(-4.4,joint-1.25,8.8,2.5),1,1);
        dc.Pop(); dc.Pop(); dc.Pop();
    }

    private static void Bird(DrawingContext dc)
    {
        // Peacock on one bamboo, with seven eyed tail feathers.
        for(int i=-3;i<=3;i++)
        {
            dc.PushTransform(new RotateTransform(i*18,25,34));
            dc.DrawEllipse(Green,null,new Point(25,20),4.1,13);
            dc.DrawEllipse(Light,null,new Point(25,14),3,5);
            dc.DrawEllipse(Blue,null,new Point(25,13),1.9,3.1);
            dc.Pop();
        }
        dc.DrawGeometry(Blue,new Pen(Ivory,1.1),Geometry.Parse(
            "M34,25 C21,21 23,34 16,36 Q8,39 6,56 L19,48 C34,53 37,42 31,34 Q27,29 34,30Z"));
        dc.DrawGeometry(Gold,null,Geometry.Parse("M33,26 L41,29 33,30 Z"));
        dc.DrawEllipse(Ivory,null,new Point(30,27.5),1.1,1.1);
        dc.DrawGeometry(Red,null,Geometry.Parse("M12,45 Q18,32 29,38 Q23,47 12,45Z"));
        dc.DrawLine(new Pen(Red,2),new Point(24,49),new Point(26,56));
        dc.DrawLine(new Pen(Green,2),new Point(18,56),new Point(36,56));
    }
}
