namespace BottleneckShift.View {
  public static class HudLayout {
    public const float SafeShare = 0.05f;
    public const float SafeX = UiKit.ReferenceWidth * SafeShare;
    public const float SafeY = UiKit.ReferenceHeight * SafeShare;
    public const float RowHeight = 124f;
    public const float Gap = 16f;
    public const float CardGap = 12f;
    public const float ClockWidth = 236f;
    public const float CashWidth = 400f;
    public const float Bottom = SafeY + RowHeight;
    public const float OrdersLeft = SafeX + ClockWidth + Gap;
    public const float OrdersWidth = UiKit.ReferenceWidth - OrdersLeft - CashWidth - Gap - SafeX;
    public const int ValueTextSize = 36;
    public const int SmallTextSize = 32;
  }
}
