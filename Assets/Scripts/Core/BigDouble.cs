using System;
using System.Globalization;
using UnityEngine;

namespace ProgressiveSample
{
    /// <summary>
    /// Exponential floating-point number (mantissa * 10^exponent) supporting up to 10^(9*10^18)
    /// for 50+ hour incremental scaling without int/double overflow.
    /// </summary>
    [Serializable]
    public struct BigDouble : IComparable<BigDouble>, IEquatable<BigDouble>
    {
        public double mantissa;
        public long exponent;

        private static readonly string[] Suffixes =
        {
            "", "K", "M", "B", "T", "Qa", "Qi", "Sx", "Sp", "Oc", "No",
            "Dc", "UDc", "DDc", "TDc", "QaDc", "QiDc", "SxDc", "SpDc", "OcDc", "NoDc", "Vg"
        };

        public static readonly BigDouble Zero = new(0.0, 0);
        public static readonly BigDouble One = new(1.0, 0);

        public BigDouble(double mantissa, long exponent)
        {
            this.mantissa = mantissa;
            this.exponent = exponent;
            Normalize();
        }

        public BigDouble(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value) || value == 0.0)
            {
                mantissa = 0.0;
                exponent = 0;
                return;
            }

            double sign = value < 0 ? -1.0 : 1.0;
            double abs = Math.Abs(value);
            double log = Math.Floor(Math.Log10(abs));
            exponent = (long)log;
            mantissa = sign * (abs / Math.Pow(10.0, log));
            Normalize();
        }

        private void Normalize()
        {
            if (mantissa == 0.0 || double.IsNaN(mantissa) || double.IsInfinity(mantissa))
            {
                mantissa = 0.0;
                exponent = 0;
                return;
            }

            double abs = Math.Abs(mantissa);
            if (abs < 1.0 || abs >= 10.0)
            {
                long shift = (long)Math.Floor(Math.Log10(abs));
                mantissa /= Math.Pow(10.0, shift);
                exponent += shift;
            }

            // Guard floating-point rounding near 10.0 or 1.0 without leaving mantissa < 1.0
            abs = Math.Abs(mantissa);
            if (abs >= 10.0 - 1e-12)
            {
                mantissa = mantissa < 0.0 ? -1.0 : 1.0;
                exponent += 1;
            }
            else if (abs < 1.0 && abs > 0.0)
            {
                mantissa *= 10.0;
                exponent -= 1;
            }
        }

        public BigDouble Normalized() => new(mantissa, exponent);

        public bool IsZero => mantissa == 0.0;

        public double ToDouble()
        {
            if (mantissa == 0.0) return 0.0;
            if (exponent > 307) return mantissa > 0 ? double.MaxValue : double.MinValue;
            if (exponent < -307) return 0.0;
            return mantissa * Math.Pow(10.0, exponent);
        }

        public int ToIntSafe()
        {
            double d = ToDouble();
            if (d >= int.MaxValue) return int.MaxValue;
            if (d <= int.MinValue) return int.MinValue;
            return (int)Math.Round(d);
        }

        public BigDouble Floor()
        {
            if (exponent < 0) return mantissa >= 0 ? Zero : new BigDouble(-1.0);
            if (exponent >= 15) return this;
            return new BigDouble(Math.Floor(ToDouble()));
        }

        public BigDouble Ceiling()
        {
            if (exponent < 0) return mantissa > 0 ? One : Zero;
            if (exponent >= 15) return this;
            return new BigDouble(Math.Ceiling(ToDouble()));
        }

        public static BigDouble Pow(BigDouble basis, double power)
        {
            if (power == 0.0) return One;
            if (basis.mantissa <= 0.0) return Zero;

            double log10Result = (Math.Log10(basis.mantissa) + basis.exponent) * power;
            long newExp = (long)Math.Floor(log10Result);
            double frac = log10Result - newExp;
            return new BigDouble(Math.Pow(10.0, frac), newExp);
        }

        public static BigDouble Pow(double basis, double power) => Pow(new BigDouble(basis), power);

        public static BigDouble Max(BigDouble a, BigDouble b) => a >= b ? a : b;
        public static BigDouble Min(BigDouble a, BigDouble b) => a <= b ? a : b;

        public static BigDouble operator +(BigDouble a, BigDouble b)
        {
            if (a.mantissa == 0.0) return b;
            if (b.mantissa == 0.0) return a;

            long diff = a.exponent - b.exponent;
            if (diff > 16) return a;
            if (diff < -16) return b;

            double combined = a.mantissa * Math.Pow(10.0, diff) + b.mantissa;
            return new BigDouble(combined, b.exponent);
        }

        public static BigDouble operator -(BigDouble a, BigDouble b) => a + new BigDouble(-b.mantissa, b.exponent);

        public static BigDouble operator *(BigDouble a, BigDouble b)
        {
            if (a.mantissa == 0.0 || b.mantissa == 0.0) return Zero;
            return new BigDouble(a.mantissa * b.mantissa, a.exponent + b.exponent);
        }

        public static BigDouble operator *(BigDouble a, double b) => a * new BigDouble(b);
        public static BigDouble operator *(double a, BigDouble b) => new BigDouble(a) * b;

        public static BigDouble operator /(BigDouble a, BigDouble b)
        {
            if (b.mantissa == 0.0) return Zero;
            if (a.mantissa == 0.0) return Zero;
            return new BigDouble(a.mantissa / b.mantissa, a.exponent - b.exponent);
        }

        public static BigDouble operator /(BigDouble a, double b) => a / new BigDouble(b);

        public int CompareTo(BigDouble other)
        {
            if (mantissa == 0.0 && other.mantissa == 0.0) return 0;
            if (mantissa >= 0.0 && other.mantissa < 0.0) return 1;
            if (mantissa < 0.0 && other.mantissa >= 0.0) return -1;
            if (mantissa == 0.0) return other.mantissa > 0.0 ? -1 : 1;
            if (other.mantissa == 0.0) return mantissa > 0.0 ? 1 : -1;

            int sign = mantissa > 0.0 ? 1 : -1;
            if (exponent != other.exponent)
                return exponent > other.exponent ? sign : -sign;

            if (Math.Abs(mantissa - other.mantissa) < 1e-11)
                return 0;

            return mantissa.CompareTo(other.mantissa);
        }

        public bool Equals(BigDouble other) =>
            exponent == other.exponent && Math.Abs(mantissa - other.mantissa) < 1e-11;

        public override bool Equals(object obj) => obj is BigDouble other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Math.Round(mantissa, 10), exponent);

        public static bool operator ==(BigDouble a, BigDouble b) => a.Equals(b);
        public static bool operator !=(BigDouble a, BigDouble b) => !a.Equals(b);
        public static bool operator <(BigDouble a, BigDouble b) => a.CompareTo(b) < 0;
        public static bool operator >(BigDouble a, BigDouble b) => a.CompareTo(b) > 0;
        public static bool operator <=(BigDouble a, BigDouble b) => a.CompareTo(b) <= 0;
        public static bool operator >=(BigDouble a, BigDouble b) => a.CompareTo(b) >= 0;

        public static implicit operator BigDouble(double value) => new(value);
        public static implicit operator BigDouble(int value) => new(value);
        public static implicit operator BigDouble(long value) => new(value);
        public static implicit operator BigDouble(float value) => new(value);

        public string Format(int decimals = 2, bool integerBelowThousand = true)
        {
            if (mantissa == 0.0) return "0";

            string sign = mantissa < 0 ? "-" : "";
            double absMantissa = Math.Abs(mantissa);

            if (exponent < 0)
            {
                double small = ToDouble();
                return Math.Abs(small) < 0.01 ? "0" : small.ToString("F2", CultureInfo.InvariantCulture);
            }

            if (exponent < 3)
            {
                double val = absMantissa * Math.Pow(10.0, exponent);
                if (integerBelowThousand && Math.Abs(val - Math.Round(val)) < 0.05)
                {
                    long rounded = (long)Math.Round(val);
                    if (rounded < 1000)
                        return sign + rounded.ToString(CultureInfo.InvariantCulture);
                    return sign + "1.00" + Suffixes[1];
                }

                if (Math.Round(val, 1) >= 1000.0)
                    return sign + "1.00" + Suffixes[1];

                return sign + val.ToString("F1", CultureInfo.InvariantCulture);
            }

            long group = exponent / 3;
            int rem = (int)(exponent % 3);
            double scaled = absMantissa * Math.Pow(10.0, rem);

            // Handle rounding up to 1000.0 using the exact display precision
            int displayDecimals = scaled >= 100.0 ? 1 : Mathf.Clamp(decimals, 0, 2);
            double roundCheck = Math.Round(scaled, displayDecimals);
            if (roundCheck >= 1000.0)
            {
                scaled = 1.0;
                group += 1;
                displayDecimals = Mathf.Clamp(decimals, 0, 2);
            }

            if (group < Suffixes.Length)
            {
                string fmt = "F" + displayDecimals;
                return sign + scaled.ToString(fmt, CultureInfo.InvariantCulture) + Suffixes[group];
            }

            return $"{sign}{absMantissa.ToString("F2", CultureInfo.InvariantCulture)}e{exponent}";
        }

        public override string ToString() => Format();
    }
}
