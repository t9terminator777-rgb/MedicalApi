namespace MedicalApi.Security;

public static class Roles
{
    public const string Patient = "Patient";
    public const string Registrar = "Registrar";
    public const string Doctor = "Doctor";
    public const string ChiefDoctor = "ChiefDoctor";

    public const string Staff = Registrar + "," + Doctor + "," + ChiefDoctor;
    public const string Reception = Registrar + "," + ChiefDoctor;
    public const string Clinical = Doctor + "," + ChiefDoctor;
    public const string All = Patient + "," + Staff;
    public const string PatientAndClinical = Patient + "," + Clinical;

    public static bool IsKnown(string role) => role is Patient or Registrar or Doctor or ChiefDoctor;
    public static bool IsStaff(string role) => role is Registrar or Doctor or ChiefDoctor;
}
