using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
try
{
    switch (args)
    {
        case ["selftest"]: Fixture.Test(); break;
        case ["fixture"]:
            var dir = Fixture.Create();
            Session.Inspect(dir);
            Console.WriteLine("scratch/" + Path.GetFileName(dir));
            break;
        case ["check", var path]: Session.Inspect(path); break;
        default:
            Console.Error.WriteLine("Check selftest | fixture | check <synthetic-session>");
            return 2;
    }
    return 0;
}
catch (Exception e)
{
    Console.Error.WriteLine("FAIL " + (e is Local.Rejected ? e.Message : "invalid_input"));
    return 1;
}
