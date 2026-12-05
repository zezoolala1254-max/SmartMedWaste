namespace Smart_MedWaste.Models
{
    // The role names this system uses: Identity roles, the status policy, the service and the
    // controllers all read them from here. One place means a typo cannot silently turn a
    // permission check into a denial (a mistyped string just returns false, with no error).
    public static class AppRoles
    {
        public const string Admin = "Admin";
        public const string Facility = "Facility";
        public const string Carrier = "Carrier";
        public const string Station = "Station";

        public static readonly IReadOnlyList<string> All = [Admin, Facility, Carrier, Station];

        // Role sets for [Authorize(Roles = ...)]. Attribute arguments must be compile-time
        // constants, so they are built from the names above.
        public const string AnyRole = Admin + "," + Facility + "," + Carrier + "," + Station;
        public const string AdminOrFacility = Admin + "," + Facility;
        public const string AdminOrCarrier = Admin + "," + Carrier;
        public const string AdminOrStation = Admin + "," + Station;
        public const string StatusChangers = Admin + "," + Carrier + "," + Station;
        public const string Cancellers = Admin + "," + Facility + "," + Carrier;

        // Exact, case-sensitive match. "carrier", "", "Carrier " and null are not roles here.
        public static bool IsKnown(string? role) => role is Admin or Facility or Carrier or Station;
    }
}
