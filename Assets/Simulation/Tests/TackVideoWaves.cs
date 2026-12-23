using W = GerstnerWaveController.HeldWave;

/// <summary>
/// The waves round the boat in the filmed tack (London 2012), wave by wave, the same as ReferenceData/london2012_tack_waves.csv (change both).
/// Read 2026-12-23 from 24 stills over 5.75 s: the stills are laid on each other by the wakes' foam, turned to the water plane, and waves that move
/// by the deep-water law are fitted to the brightness within about 10 m of the boat. Measured: direction, length, phase and relative size.
/// Tested on stills the fit had not seen: correlation 0.46 to 0.51; the same with time reversed (noise) 0.0.
/// From theory: the size, 0.12 m significant, is what the JONSWAP growth law gives for 2.1 m long waves in 16 kn (0.8 km of fetch); and which side of
/// a wave is bright (slopes facing away from the camera reflect more sky), so crest and trough could be the wrong way round (-tackopt sweep=8).
/// Waves longer than 3.6 m could not be told from changes of light and are left out. Outside the fitted time and place the pattern is only a guess.
/// Each: towards (degrees clockwise from where the wind comes from), length m, amplitude m, phase at the hull's middle when the turn is seen.
/// </summary>
public static class TackVideoWaves
{
    public static readonly W[] Waves =
    {
        new W(194.5f, 2.148f, 0.01459f, 1.0602f), new W(209.5f, 2.262f, 0.01377f, 2.0584f), new W(202.0f, 2.262f, 0.01273f, 6.2316f), new W(187.0f, 2.040f, 0.01186f, 1.7886f),
        new W(187.0f, 2.148f, 0.01162f, 3.0215f), new W(202.0f, 2.148f, 0.01015f, 4.1880f), new W(202.0f, 1.938f, 0.00956f, 0.1374f), new W(209.5f, 2.781f, 0.00904f, 0.2146f),
        new W(194.5f, 1.840f, 0.00886f, 5.7154f), new W(209.5f, 2.382f, 0.00755f, 2.6906f), new W(209.5f, 1.660f, 0.00657f, 0.1811f), new W(179.5f, 2.040f, 0.00657f, 1.3688f),
        new W(202.0f, 2.781f, 0.00655f, 5.3609f), new W(209.5f, 1.938f, 0.00653f, 1.9541f), new W(194.5f, 1.938f, 0.00622f, 1.1741f), new W(187.0f, 1.660f, 0.00609f, 2.1620f),
        new W(194.5f, 1.748f, 0.00604f, 3.1290f), new W(187.0f, 2.382f, 0.00599f, 3.2704f), new W(209.5f, 1.748f, 0.00580f, 2.6169f), new W(194.5f, 1.576f, 0.00561f, 5.4846f),
        new W(217.0f, 2.928f, 0.00554f, 0.0161f), new W(217.0f, 1.840f, 0.00533f, 3.0069f), new W(202.0f, 1.660f, 0.00532f, 0.9519f), new W(217.0f, 2.040f, 0.00511f, 3.3923f),
        new W(209.5f, 1.576f, 0.00443f, 3.5035f), new W(224.5f, 2.382f, 0.00434f, 3.3516f), new W(179.5f, 2.508f, 0.00431f, 0.1205f), new W(187.0f, 1.422f, 0.00369f, 4.3023f),
        new W(179.5f, 1.840f, 0.00341f, 4.5854f), new W(224.5f, 1.576f, 0.00321f, 1.6033f)
    };
}
