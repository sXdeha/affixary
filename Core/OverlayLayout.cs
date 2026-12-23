using System.Drawing;
namespace Lens;

public static class OverlayLayout {
    public static Rectangle Area(Rectangle primary,Rectangle? game,bool primaryOnly)=>
        !primaryOnly && game is {Width:>0,Height:>0} bounds ? bounds : primary;
    public static Rectangle CloseBounds(Rectangle panel,int dpi){
        int Scale(int px)=>(int)Math.Round(px*dpi/96d);
        return new(panel.Right-Scale(40),panel.Top+Scale(9),Scale(30),Scale(30));
    }
    public static Point Clamp(Rectangle area,Size size,Point pt)=>new(
        Math.Clamp(pt.X,area.Left,Math.Max(area.Left,area.Right-size.Width)),
        Math.Clamp(pt.Y,area.Top,Math.Max(area.Top,area.Bottom-size.Height)));
    public static Point SavePoint(Rectangle area,Size size,Point pt){
        var c=Clamp(area,size,pt);
        return new((int)Math.Round(10000d*(c.X-area.Left)/Math.Max(1,area.Width-size.Width)),
            (int)Math.Round(10000d*(c.Y-area.Top)/Math.Max(1,area.Height-size.Height)));
    }
    public static Point RestorePoint(Rectangle area,Size size,int x,int y)=>Clamp(area,size,new Point(
        area.Left+(int)Math.Round(Math.Max(0,area.Width-size.Width)*Math.Clamp(x,0,10000)/10000d),
        area.Top+(int)Math.Round(Math.Max(0,area.Height-size.Height)*Math.Clamp(y,0,10000)/10000d)));
    public static Point Locate(Rectangle area,Point cursor,Size panel,int gap,string position){
        int left=area.Left+gap,top=area.Top+gap;
        int right=area.Right-panel.Width-gap,bottom=area.Bottom-panel.Height-gap;
        int x=position.EndsWith("left",StringComparison.Ordinal)?left:right;
        int y=position.StartsWith("Bottom",StringComparison.Ordinal)?bottom:top;
        if(position=="Near pointer" && area.Contains(cursor)){
            x=cursor.X+gap<=right?cursor.X+gap:cursor.X-panel.Width-gap;
            y=cursor.Y+gap<=bottom?cursor.Y+gap:cursor.Y-panel.Height-gap;
        }
        int Bound(int v,int start,int end)=>end>=start?Math.Clamp(v,start,end):start-gap;
        return new(Bound(x,left,right),Bound(y,top,bottom));
    }
}
