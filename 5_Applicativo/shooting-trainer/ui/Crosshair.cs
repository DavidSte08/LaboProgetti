using Godot;

// Mirino al centro dello schermo (REQ-005_1), disegnato da codice.
// Le quattro linee si allontanano dal centro quando la dispersione aumenta (mirino dinamico, REQ-012).
public partial class Crosshair : Control
{
    private const float BaseGap = 8f;        // distanza delle linee dal centro, in pixel, senza dispersione
    private const float PixelsPerDegree = 15f; // circa 1080 px / 70° di campo visivo
    private const float LineLength = 12f;

    private float _gap = BaseGap;

    // spreadDegrees: cono di dispersione attuale dell'arma.
    public void SetSpread(float spreadDegrees)
    {
        float gap = BaseGap + spreadDegrees * PixelsPerDegree;
        if (Mathf.IsEqualApprox(gap, _gap)) return;
        _gap = gap;
        QueueRedraw();
    }

    public override void _Draw()
    {
        Vector2 c = Size / 2;
        DrawLines(c, new Color(0, 0, 0, 0.6f), 5f);   // contorno scuro, leggibile su ogni sfondo
        DrawLines(c, Colors.White, 2.5f);
        DrawCircle(c, 3f, new Color(0, 0, 0, 0.6f));
        DrawCircle(c, 2f, Colors.White);
    }

    private void DrawLines(Vector2 c, Color color, float width)
    {
        foreach (var d in new[] { Vector2.Up, Vector2.Down, Vector2.Left, Vector2.Right })
            DrawLine(c + d * _gap, c + d * (_gap + LineLength), color, width, true);
    }
}
