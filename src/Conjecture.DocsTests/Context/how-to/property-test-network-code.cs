using System.Net.Mail;

public static class EmailValidator
{
    public static bool IsValid(string address) => address.Contains('@');
}
