// Grounded gait uses the same stride length and joint update rules as Pale Horse.
// The phase is in half-strides. Cache the fraction only, so long rounds keep precision.
internal struct ContactGait {
    float fraction;
    internal static float Span(float metresPerSecond) => .75f + .11f * metresPerSecond;
    internal static float Knee(bool sprint, bool leading) => sprint ? (leading ? 12f : 58f) : 10f;

    internal static float DenseCap(bool sprint, bool far) => far ? 2.5f : sprint ? 3.0f : 2.75f;

    // Let long fast steps cover more ground when many rigs share a cell.
    // The fractional phase survives pressure changes and rapid reversals.
    internal int Advance(float metres, float speed, bool dense=false, float cap=3.0f){
        float span=Span(speed);
        if(dense && cap>0f && speed>cap*span)span=speed/cap;
        fraction += metres / span;
        int crossings=(int)fraction;
        fraction-=crossings;
        return crossings;
    }
}
