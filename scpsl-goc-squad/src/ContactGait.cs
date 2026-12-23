// Grounded gait uses the same stride length and joint update rules as Pale Horse.
// The phase is in half-strides. Cache the fraction only, so long rounds keep precision.
internal struct ContactGait {
    float fraction;
    internal static float Span(float metresPerSecond) => .75f + .11f * metresPerSecond;
    internal static float Knee(bool sprint, bool leading) => sprint ? (leading ? 12f : 58f) : 10f;

    // Let long fast steps cover more ground when many rigs share a cell.
    // The fractional phase survives pressure changes and rapid reversals.
    internal int Advance(float metres, float speed, bool dense=false){
        float span=Span(speed);
        if(dense && speed>3.6f*span)span=speed/3.6f;
        fraction += metres / span;
        int crossings=(int)fraction;
        fraction-=crossings;
        return crossings;
    }
}
