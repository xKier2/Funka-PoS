using SQLite;

namespace Funka.Data;

public partial class FunkaDatabase
{
    readonly string _dbPath;
    SQLiteAsyncConnection? conn;

    public string StatusMessage { get; set; } = "";

    public const string SeedEmployeeCode = "123";
    public const string SeedEmployeeName = "Kier Gabriel";
    public const string SeedEmployeePassword = "123";

    public FunkaDatabase(string dbPath) => _dbPath = dbPath;

    private async Task Init()
    {
        if (conn != null)
            return;

        conn = new SQLiteAsyncConnection(_dbPath);

        await conn.CreateTableAsync<PosSettings>();
        await conn.CreateTableAsync<Categories>();
        await conn.CreateTableAsync<MenuItems>();
        await conn.CreateTableAsync<MenuOptionGroups>();
        await conn.CreateTableAsync<MenuOptionChoices>();
        await conn.CreateTableAsync<ActiveCartItems>();
        await conn.CreateTableAsync<Orders>();
        await conn.CreateTableAsync<OrderItems>();
        await conn.CreateTableAsync<Employees>();

        if (await conn.Table<Categories>().CountAsync() == 0)
            await DatabaseSeeder.SeedAsync(conn);

        var starter = await conn.Table<Employees>().Where(e => e.EmployeeCode == SeedEmployeeCode).FirstOrDefaultAsync();
        if (starter == null)
        {
            await conn.InsertAsync(new Employees
            {
                EmployeeCode = SeedEmployeeCode,
                FullName = SeedEmployeeName,
                Password = SeedEmployeePassword,
                IsActive = true
            });
        }
        else if (starter.Password == "")
        {
            starter.FullName = SeedEmployeeName;
            starter.Password = SeedEmployeePassword;
            starter.IsActive = true;
            await conn.UpdateAsync(starter);
        }
    }
}

