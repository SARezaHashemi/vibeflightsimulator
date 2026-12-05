using Godot;

/**
 * Engines: two General Electric J79-GE-17A afterburning turbojets.
 *
 * The lever maps to dry (military) thrust up to MIL_THROTTLE and then lights
 * the afterburner for the last quarter of travel. Thrust falls with air
 * density but gains a little from ram compression as the aircraft goes
 * supersonic, which is what lets the Phantom hold Mach 2.2 upstairs while the
 * thick air at sea level caps it around Mach 1.15.
 */
public static class Propulsion
{
    /** Combined thrust of both engines at an altitude and spooled lever, in N. */
    public static float ThrustForce(float altitude, float spool, float speed)
    {
        float densityRatio = Aero.AirDensity(altitude) / Config.RHO_SEA;
        float lapse = Mathf.Pow(QMath.Clamp(densityRatio, 0.02f, 1.2f), Config.THRUST_LAPSE);

        float lever = QMath.Clamp(spool / Config.MIL_THROTTLE, 0f, 1f);
        float thrust = Config.THRUST_MIL * (Config.ENGINE_IDLE + (1f - Config.ENGINE_IDLE) * lever);

        if (spool > Config.MIL_THROTTLE)
        {
            float ab = (spool - Config.MIL_THROTTLE) / (1f - Config.MIL_THROTTLE);
            thrust += (Config.THRUST_AB - Config.THRUST_MIL) * ab;
        }

        // Inlet ram pressure recovers with Mach; a modest gain keeps the
        // supersonic ceiling realistic without inflating sea-level thrust.
        float mach = Mathf.Max(0f, speed) / Config.SPEED_OF_SOUND;
        float ram = 1f + Config.RAM_THRUST_PER_MACH * mach;

        // Near the service ceiling the engines lose corrected mass flow faster
        // than the simple density lapse captures, which gives the top speed a
        // peak around 12 km instead of letting it run away in thin air.
        float ceiling = 1f - Config.THRUST_CEILING_FADE *
            Mathf.Max(0f, altitude - Config.THRUST_CEILING_ALT) / 1000f;
        return thrust * lapse * ram * Mathf.Max(0.2f, ceiling);
    }
}
