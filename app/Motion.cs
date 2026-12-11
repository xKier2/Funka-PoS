namespace Funka;

/// <summary>Animation timings read from the Figma prototype connections (exact values).</summary>
public static class Motion
{
    // Home card -> dish Slider: Open overlay, MOVE_IN from bottom, 500ms EASE_IN.
    // Overlay: bottom-center, backdrop #000 @ 25%, close on tap outside; Grabber: drag to close.
    public const uint SheetIn = 500;
    public static readonly Easing SheetInEasing = Easing.CubicIn;          // Figma EASE_IN = cubic-bezier(0.42,0,1,1)
    public const uint SheetOut = 300;                                       // reverse of MOVE_IN (not specified; keep snappy)
    public static readonly Easing SheetOutEasing = Easing.CubicOut;
    public const double BackdropOpacity = 0.25;

    // Option row header tap: SMART_ANIMATE 280ms EASE_IN_AND_OUT (expand/collapse, chevron flip).
    public const uint AccordionToggle = 280;
    // Choice chip tap: SMART_ANIMATE 240ms EASE_IN_AND_OUT (chip fill swap, summary update, row collapses).
    public const uint ChipSelect = 240;
    // Quantity +/-: SMART_ANIMATE 160ms EASE_IN_AND_OUT.
    public const uint Quantity = 160;
    public static readonly Easing InOut = Easing.CubicInOut;

    // "Add to Order": NAVIGATE to Home - Active Order, SMART_ANIMATE 250ms EASE_OUT
    // (sheet leaves, floating Active Order bar appears).
    public const uint AddToOrder = 250;
    public static readonly Easing AddToOrderEasing = Easing.CubicOut;

    // Payment popups (Generate QR -> QRPh popup, Confirm Cash -> Success, QR Confirm -> Success swap):
    // DISSOLVE 200ms EASE_IN_AND_OUT, centered, backdrop #000 @ 25%, tap outside does nothing.
    public const uint Dissolve = 200;

    // Category switches, back buttons, Active Order bar -> Confirm Order, receipt/new order: instant.
}
