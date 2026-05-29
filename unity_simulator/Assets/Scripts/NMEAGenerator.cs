using System;
using System.Text;

namespace AUV.Simulation
{
    public static class NMEAGenerator
    {
        public static string GenerateDBT(double depthMeters)
        {
            double depthFeet = depthMeters * 3.28084;
            double depthFathoms = depthMeters * 0.546807;

            StringBuilder sentence = new StringBuilder();
            sentence.Append("$SDDBT,");
            sentence.AppendFormat("{0:F2},f,", depthFeet);
            sentence.AppendFormat("{0:F2},M,", depthMeters);
            sentence.AppendFormat("{0:F2},F", depthFathoms);

            string checksum = CalculateChecksum(sentence.ToString());
            sentence.AppendFormat("*{0}\r\n", checksum);

            return sentence.ToString();
        }

        public static string GenerateDPT(double depthMeters, double offset = 0)
        {
            StringBuilder sentence = new StringBuilder();
            sentence.Append("$SDDPT,");
            sentence.AppendFormat("{0:F2},", depthMeters);
            sentence.AppendFormat("{0:F2}", offset);

            string checksum = CalculateChecksum(sentence.ToString());
            sentence.AppendFormat("*{0}\r\n", checksum);

            return sentence.ToString();
        }

        public static string GenerateGGA(double latitude, double longitude, DateTime? time = null)
        {
            DateTime currentTime = time ?? DateTime.UtcNow;
            string timeStr = currentTime.ToString("HHmmss.ff");

            string latNMEA = ConvertToNMEACoordinate(latitude, true);
            string lonNMEA = ConvertToNMEACoordinate(longitude, false);

            string latDir = latitude >= 0 ? "N" : "S";
            string lonDir = longitude >= 0 ? "E" : "W";

            StringBuilder sentence = new StringBuilder();
            sentence.Append("$GPGGA,");
            sentence.AppendFormat("{0},", timeStr);
            sentence.AppendFormat("{0},{1},", latNMEA, latDir);
            sentence.AppendFormat("{0},{1},", lonNMEA, lonDir);
            sentence.Append("1,08,1.0,");
            sentence.AppendFormat("{0:F1},M,", 10.0);
            sentence.Append("0.0,M,,");

            string checksum = CalculateChecksum(sentence.ToString());
            sentence.AppendFormat("*{0}\r\n", checksum);

            return sentence.ToString();
        }

        public static string GenerateMWV(double windAngle, double windSpeed, string unit = "N")
        {
            StringBuilder sentence = new StringBuilder();
            sentence.Append("$WIMWV,");
            sentence.AppendFormat("{0:F1},R,", windAngle);
            sentence.AppendFormat("{0:F1},{1},A", windSpeed, unit);

            string checksum = CalculateChecksum(sentence.ToString());
            sentence.AppendFormat("*{0}\r\n", checksum);

            return sentence.ToString();
        }

        public static string GenerateHDT(double heading)
        {
            StringBuilder sentence = new StringBuilder();
            sentence.Append("$HEHDT,");
            sentence.AppendFormat("{0:F1},T", heading);

            string checksum = CalculateChecksum(sentence.ToString());
            sentence.AppendFormat("*{0}\r\n", checksum);

            return sentence.ToString();
        }

        public static string GenerateXDR(
            double waterDensity, double densityAnomaly,
            double waterTemperature, double temperatureAnomaly,
            double waterSalinity, double buoyancyForce,
            double ballastAdjustment, double performanceFactor,
            bool inPlume, bool emergencyAscent)
        {
            StringBuilder sentence = new StringBuilder();
            sentence.Append("$SDXDR,");

            sentence.AppendFormat("D,{0:F3},K,WDEN,", waterDensity);
            sentence.AppendFormat("D,{0:F3},K,DANM,", densityAnomaly);
            sentence.AppendFormat("C,{0:F2},C,WTEM,", waterTemperature);
            sentence.AppendFormat("C,{0:F2},C,TANM,", temperatureAnomaly);
            sentence.AppendFormat("S,{0:F2},P,SALT,", waterSalinity);
            sentence.AppendFormat("N,{0:F2},N,BUOY,", buoyancyForce);
            sentence.AppendFormat("N,{0:F2},N,BALL,", ballastAdjustment);
            sentence.AppendFormat("R,{0:F3},R,PERF,", performanceFactor);
            sentence.AppendFormat("B,{0},B,PLME,", inPlume ? 1 : 0);
            sentence.AppendFormat("B,{0},B,EMAS", emergencyAscent ? 1 : 0);

            string checksum = CalculateChecksum(sentence.ToString());
            sentence.AppendFormat("*{0}\r\n", checksum);

            return sentence.ToString();
        }

        private static string ConvertToNMEACoordinate(double decimalDegrees, bool isLatitude)
        {
            double absDegrees = Math.Abs(decimalDegrees);
            int degrees = (int)absDegrees;
            double minutes = (absDegrees - degrees) * 60.0;

            if (isLatitude)
            {
                return string.Format("{0:00}{1:00.0000}", degrees, minutes);
            }
            else
            {
                return string.Format("{0:000}{1:00.0000}", degrees, minutes);
            }
        }

        public static string CalculateChecksum(string sentence)
        {
            int checksum = 0;
            int startIndex = sentence.StartsWith("$") ? 1 : 0;

            for (int i = startIndex; i < sentence.Length; i++)
            {
                checksum ^= (byte)sentence[i];
            }

            return checksum.ToString("X2");
        }

        public static bool ValidateChecksum(string sentence)
        {
            int asteriskIndex = sentence.IndexOf('*');
            if (asteriskIndex == -1 || asteriskIndex + 3 > sentence.Length)
                return false;

            string providedChecksum = sentence.Substring(asteriskIndex + 1, 2);
            string sentenceWithoutChecksum = sentence.Substring(0, asteriskIndex);
            string calculatedChecksum = CalculateChecksum(sentenceWithoutChecksum);

            return string.Equals(providedChecksum, calculatedChecksum, StringComparison.OrdinalIgnoreCase);
        }
    }
}
