using System.Text.RegularExpressions;

namespace Funka.Data;

public partial class FunkaDatabase
{
    public async Task<Employees?> SignIn(string employeeCode, string password)
    {
        try
        {
            await Init();
            string code = (employeeCode ?? "").Trim();
            if (!Regex.IsMatch(code, @"^[0-9]+$") || !Regex.IsMatch(password ?? "", @"^[0-9]+$"))
                return null;

            return await conn!.Table<Employees>()
                .Where(e => e.EmployeeCode == code && e.Password == password && e.IsActive)
                .FirstOrDefaultAsync();
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to sign in. {ex.Message}";
            return null;
        }
    }

    public async Task<string> AddStaff(string employeeCode, string fullName, string password)
    {
        try
        {
            await Init();
            string code = (employeeCode ?? "").Trim();
            string name = (fullName ?? "").Trim();
            if (code == "" || name == "")
                return "Enter the employee ID and full name.";
            if (!Regex.IsMatch(code, @"^[0-9]+$"))
                return "Employee ID must contain numbers only.";
            if (!Regex.IsMatch(password ?? "", @"^[0-9]+$"))
                return "Password must contain numbers only.";
            if (password!.Length < 6)
                return "The password needs at least 6 digits.";
            if (await conn!.Table<Employees>().Where(e => e.EmployeeCode == code).CountAsync() > 0)
                return $"{code} is already used by another account.";

            await conn.InsertAsync(new Employees
            {
                EmployeeCode = code,
                FullName = name,
                Password = password,
                IsActive = true
            });
            return "";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to add staff. {ex.Message}";
            return StatusMessage;
        }
    }
}

