namespace SmTurn;

/// <summary>Çift tamponlu, odak ve fare tekerleği alabilen çizim paneli.</summary>
public sealed class CamCanvas : Panel
{
    public CamCanvas()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        TabStop = true;
        SetStyle(ControlStyles.Selectable | ControlStyles.AllPaintingInWmPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (FindForm()?.ContainsFocus == true) Focus();
    }
}
