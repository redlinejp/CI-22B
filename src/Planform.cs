using System;

namespace CI22B
{
    // All dimensions in aircraft metres, measured from the CI-22 root. Work in the
    // starboard half plane so the same section fits both sides, regardless of vertex order.
    internal enum Piece { None, Shoulder, Outer, Cap, Flap, Aileron, Light, Fairing, Nacelle,
                          Fin, Skeg, Rudder, Tailplane, Elevator, Glove }

    internal static class Planform
    {
        internal const float Leading = 1.07616f, Trailing = -.98543f;
        internal const float RollHeight=.1649173145f, RollAxis=-.2915f;
        internal const float PitchAxis=-5.00365f+.035f, TipSeam=5.647f;
        internal const float YawHinge = -4.99165f;
        internal const float InnerStation = 2.97f, OuterStation = 4.12f;
        internal const float RailHeight = -.155f, RailZ = .255f;
        internal const float FinAxis = 1.82f;

        internal static Piece Identify(string name)
        {
            if (!name.StartsWith("COIN_", StringComparison.Ordinal)) return Piece.None;
            switch (name.Split('_')[1])
            {
                case "wing1": return name.EndsWith("_LOD0",StringComparison.Ordinal) ? Piece.Glove:Piece.None;
                case "wing2": return name.EndsWith("_colmesh_a", StringComparison.Ordinal) ? Piece.Fairing : Piece.Shoulder;
                case "wing3": return Piece.Outer;
                case "wingtip": return Piece.Cap;
                case "flap": return Piece.Flap;
                case "aileron": return Piece.Aileron;
                case "navLight": return Piece.Light;
                case "nacelle": return name.EndsWith("_LOD0",StringComparison.Ordinal) ? Piece.Nacelle:Piece.None;
                case "vstab1": return Piece.Fin;
                case "vstab2": return Piece.Skeg;
                case "rudder": return Piece.Rudder;
                case "hstab": return Piece.Tailplane;
                case "elevator": return Piece.Elevator;
                default: return Piece.None;
            }
        }

        static float Clamp(float t) { return t < 0 ? 0 : (t > 1 ? 1 : t); }

        // Only the detailed wing has these two mounting islands.
        internal static int FirstRail(Piece part)
        {
            return part==Piece.Shoulder ? 112 : part==Piece.Outer ? 95 : 0;
        }
        internal static int RailCount(Piece part)
        {
            return part==Piece.Shoulder ? 68 : part==Piece.Outer ? 74 : 0;
        }
        internal static bool Rail(Piece part, int i)
        {
            return (uint)(i-FirstRail(part)) < (uint)RailCount(part);
        }

        internal static void Mount(Piece part, int i, ref float x, ref float y, ref float z)
        {
            if (!Rail(part,i)) throw new ArgumentException("Unexpected wing station");
            float side = x < 0 ? -1f : 1f;
            x *= side;
            FitRail(part==Piece.Shoulder,ref x,ref y,ref z);
            x *= side;
        }

        static float Soft(float u) { u=Clamp(u); return u*u*(3f-2f*u); }

        static void FitRail(bool inner, ref float x, ref float y, ref float z)
        {
            if (inner)
            {
                float dx = x - 2.616f, dy = y - .21374f;
                // Undo the old roll about the store attachment, then extend the web
                // through the lower skin. The hardpoint itself is rigid and unscaled.
                float height = (dy - dx) * .707106781f;
                x = InnerStation + (dx + dy) * .707106781f;
                z = RailZ + (z - .29049f) * 1.155f;
                y = RailHeight + height * 1.57f + (.038f-.049f*(z-RailZ))*Clamp((height-.055f)/.085f);
            }
            else
            {
                float height = y - .31576f;
                x = OuterStation + (x - 4.1044f) * 1.14f;
                z = RailZ + (z - .46739f) * .97f;
                y = RailHeight + height * .98f + (.029f-.018f*(z-RailZ))*Clamp((height-.055f)/.12f);
            }
            y=Math.Min(y,.178f+.042f*z);
            // Reshape the mounting flange only. The store attachment and
            // all lower fuselage stations are independent of this web.
            x+=.065f*((inner?InnerStation:OuterStation)-x);
            if(!inner)y+=.021f*Soft((z-.3f)/.42f)*Clamp((y-.023f)/.10f);
            z+=.070f*Clamp((.21f-z)/.39f)*Clamp((z-Trailing)/.406f);
            z+=.050f*Soft((.56f-z)/.795f)*Soft((y+.018f)/.157f);
        }
    }
}
