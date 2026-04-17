using EntityCrypt.EFCore.Matryoshka;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EntityCrypt.EFCore.Tests;

/// <summary>
/// Integration tests with SQLite in-memory — full DbContext round-trip
/// proving Matryoshka works end-to-end with a real provider.
/// </summary>
public class SqliteIntegrationTests : IDisposable
{
    private const string MasterKey = "integration-test-key-2025";
    private readonly SqliteConnection _connection;

    public SqliteIntegrationTests()
    {
        // Shared in-memory connection (stays open for test lifetime)
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
    }

    public void Dispose()
    {
        _connection.Dispose();
    }

    private TestDbContext CreateContext()
    {
        var builder = new DbContextOptionsBuilder<TestDbContext>();
        builder.UseSqlite(_connection);
        ((DbContextOptionsBuilder)builder).UseMatryoshka(MasterKey, m => m.ShowMigrationWarnings(false));
        var options = builder.Options;

        var ctx = new TestDbContext(options);
        ctx.Database.EnsureCreated();
        return ctx;
    }

    private JoinTestDbContext CreateJoinContext()
    {
        // Separate connection for join table tests (isolated DB)
        var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();

        var builder = new DbContextOptionsBuilder<JoinTestDbContext>();
        builder.UseSqlite(conn);
        ((DbContextOptionsBuilder)builder).UseMatryoshka(MasterKey, m => m.ShowMigrationWarnings(false));

        var ctx = new JoinTestDbContext(builder.Options);
        ctx.Database.EnsureCreated();
        return ctx;
    }

    [Fact]
    public void EnsureCreated_Succeeds_WithMatryoshka()
    {
        using var ctx = CreateContext();
        // If we got here without exception, schema creation works
        Assert.True(true);
    }

    [Fact]
    public async Task SaveAndRead_String_IsTransparent()
    {
        using var ctx = CreateContext();

        ctx.Customers.Add(new Customer
        {
            Name = "Alice Johnson",
            Email = "alice@example.com"
        });
        await ctx.SaveChangesAsync();

        // Read back — values should be transparently decrypted
        var customer = await ctx.Customers.FirstAsync();
        Assert.Equal("Alice Johnson", customer.Name);
        Assert.Equal("alice@example.com", customer.Email);
    }

    [Fact]
    public async Task SaveAndRead_NumericTypes_ArePreserved()
    {
        using var ctx = CreateContext();

        ctx.Products.Add(new Product
        {
            Name = "Widget",
            Price = 29.99m,
            Quantity = 42,
            IsActive = true
        });
        await ctx.SaveChangesAsync();

        var product = await ctx.Products.FirstAsync();
        Assert.Equal("Widget", product.Name);
        Assert.Equal(29.99m, product.Price);
        Assert.Equal(42, product.Quantity);
        Assert.True(product.IsActive);
    }

    [Fact]
    public async Task SaveAndRead_DateTime_IsPreserved()
    {
        using var ctx = CreateContext();

        var now = DateTime.UtcNow;
        ctx.Customers.Add(new Customer
        {
            Name = "Bob",
            Email = "bob@test.com",
            CreatedAt = now
        });
        await ctx.SaveChangesAsync();

        var customer = await ctx.Customers.FirstAsync();
        // DateTime round-trip might lose sub-tick precision
        Assert.Equal(now.ToString("O"), customer.CreatedAt.ToString("O"));
    }

    [Fact]
    public async Task MultipleEntities_SaveAndRead_Correctly()
    {
        using var ctx = CreateContext();

        ctx.Customers.AddRange(
            new Customer { Name = "Alice", Email = "alice@test.com" },
            new Customer { Name = "Bob", Email = "bob@test.com" },
            new Customer { Name = "Charlie", Email = "charlie@test.com" }
        );
        await ctx.SaveChangesAsync();

        var customers = await ctx.Customers.ToListAsync();
        Assert.Equal(3, customers.Count);
        Assert.Contains(customers, c => c.Name == "Alice");
        Assert.Contains(customers, c => c.Name == "Bob");
        Assert.Contains(customers, c => c.Name == "Charlie");
    }

    [Fact]
    public async Task PrimaryKey_IsPreserved_NotEncrypted()
    {
        using var ctx = CreateContext();

        ctx.Customers.Add(new Customer { Name = "Test", Email = "test@test.com" });
        await ctx.SaveChangesAsync();

        var customer = await ctx.Customers.FirstAsync();
        // PK should be a real integer, not an encrypted string
        Assert.True(customer.Id > 0);
    }

    [Fact]
    public async Task ForeignKey_Relationship_Works()
    {
        using var ctx = CreateContext();

        var customer = new Customer { Name = "Alice", Email = "alice@test.com" };
        ctx.Customers.Add(customer);
        await ctx.SaveChangesAsync();

        ctx.Orders.Add(new Order
        {
            CustomerId = customer.Id,
            OrderDate = DateTime.UtcNow,
            Total = 99.99m
        });
        await ctx.SaveChangesAsync();

        // Navigation works through encrypted schema
        var order = await ctx.Orders.Include(o => o.Customer).FirstAsync();
        Assert.Equal(customer.Id, order.CustomerId);
        Assert.Equal("Alice", order.Customer.Name);
    }

    [Fact]
    public async Task Update_Entity_Works()
    {
        using var ctx = CreateContext();

        ctx.Customers.Add(new Customer { Name = "Old Name", Email = "old@test.com" });
        await ctx.SaveChangesAsync();

        var customer = await ctx.Customers.FirstAsync();
        customer.Name = "New Name";
        customer.Email = "new@test.com";
        await ctx.SaveChangesAsync();

        // Re-read to verify
        var updated = await ctx.Customers.FirstAsync();
        Assert.Equal("New Name", updated.Name);
        Assert.Equal("new@test.com", updated.Email);
    }

    [Fact]
    public async Task Delete_Entity_Works()
    {
        using var ctx = CreateContext();

        ctx.Customers.Add(new Customer { Name = "ToDelete", Email = "del@test.com" });
        await ctx.SaveChangesAsync();

        var customer = await ctx.Customers.FirstAsync();
        ctx.Customers.Remove(customer);
        await ctx.SaveChangesAsync();

        Assert.Empty(await ctx.Customers.ToListAsync());
    }

    [Fact]
    public void TableNames_AreEncrypted_InDatabase()
    {
        using var ctx = CreateContext();

        var dbConn = ctx.Database.GetDbConnection();
        if (dbConn.State != System.Data.ConnectionState.Open)
            dbConn.Open();

        using var cmd = dbConn.CreateCommand();
        cmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' AND name != '__MatryoshkaKeyProof'";
        var tables = new List<string>();
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
            tables.Add(reader.GetString(0));

        // Table names should be encrypted (mt_xxxx format), not plain
        foreach (var table in tables)
        {
            Assert.StartsWith("mt_", table);
        }
    }

    [Fact]
    public void ColumnNames_AreEncrypted_InDatabase()
    {
        using var ctx = CreateContext();

        var dbConn = ctx.Database.GetDbConnection();
        if (dbConn.State != System.Data.ConnectionState.Open)
            dbConn.Open();

        // Get ALL mt_ tables
        using var listCmd = dbConn.CreateCommand();
        listCmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name LIKE 'mt_%'";
        var tables = new List<string>();
        using (var listReader = listCmd.ExecuteReader())
        {
            while (listReader.Read())
                tables.Add(listReader.GetString(0));
        }
        Assert.NotEmpty(tables);

        // ALL columns in ALL tables should be mc_xxxx (including PK/FK)
        foreach (var table in tables)
        {
            using var cmd = dbConn.CreateCommand();
            cmd.CommandText = $"PRAGMA table_info('{table}')";
            var columns = new List<string>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                columns.Add(reader.GetString(1));

            Assert.NotEmpty(columns);
            Assert.All(columns, col =>
                Assert.True(col.StartsWith("mc_"),
                    $"Column '{col}' in table '{table}' is not encrypted. " +
                    $"All columns (including PK/FK) should have mc_ prefix."));
        }
    }

    [Fact]
    public void JoinTable_AllColumns_AreEncrypted()
    {
        // Entity with ONLY PK/FK columns (like UserRole) — 
        // previously these had 0% column name encryption
        using var ctx = CreateJoinContext();

        var dbConn = ctx.Database.GetDbConnection();
        if (dbConn.State != System.Data.ConnectionState.Open)
            dbConn.Open();

        // Get all tables
        using var listCmd = dbConn.CreateCommand();
        listCmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name LIKE 'mt_%'";
        var tables = new List<string>();
        using (var listReader = listCmd.ExecuteReader())
        {
            while (listReader.Read())
                tables.Add(listReader.GetString(0));
        }

        // Should have 3 tables: Student, Course, StudentCourse
        Assert.Equal(3, tables.Count);

        // ALL columns in ALL tables (including join table) must be mc_xxxx
        foreach (var table in tables)
        {
            using var cmd = dbConn.CreateCommand();
            cmd.CommandText = $"PRAGMA table_info('{table}')";
            var columns = new List<string>();
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                columns.Add(reader.GetString(1));

            Assert.NotEmpty(columns);
            Assert.All(columns, col =>
                Assert.True(col.StartsWith("mc_"),
                    $"Column '{col}' in join table '{table}' is not encrypted."));
        }
    }

    [Fact]
    public async Task JoinTable_Relationships_StillWork()
    {
        // Prove FK relationships work correctly after PK/FK column name encryption
        using var ctx = CreateJoinContext();

        var student = new Student { Name = "Ahmed" };
        var course = new Course { Title = "Cryptography 101" };
        ctx.Students.Add(student);
        ctx.Courses.Add(course);
        await ctx.SaveChangesAsync();

        ctx.Set<StudentCourse>().Add(new StudentCourse
        {
            StudentId = student.Id,
            CourseId = course.Id
        });
        await ctx.SaveChangesAsync();

        // Read back through navigation
        var loaded = await ctx.Students
            .Include(s => s.StudentCourses)
            .ThenInclude(sc => sc.Course)
            .FirstAsync();

        Assert.Equal("Ahmed", loaded.Name);
        Assert.Single(loaded.StudentCourses);
        Assert.Equal("Cryptography 101", loaded.StudentCourses.First().Course.Title);
    }

    [Fact]
    public async Task RawValues_InDatabase_AreEncrypted()
    {
        using var ctx = CreateContext();

        ctx.Customers.Add(new Customer { Name = "SecretName", Email = "secret@test.com" });
        await ctx.SaveChangesAsync();

        // Read raw data through the SAME connection EF Core uses
        var dbConn = ctx.Database.GetDbConnection();
        if (dbConn.State != System.Data.ConnectionState.Open)
            await dbConn.OpenAsync();

        // Find all mt_ tables
        using var listCmd = dbConn.CreateCommand();
        listCmd.CommandText = "SELECT name FROM sqlite_master WHERE type='table' AND name LIKE 'mt_%'";
        var tables = new List<string>();
        using (var listReader = listCmd.ExecuteReader())
        {
            while (listReader.Read())
                tables.Add(listReader.GetString(0));
        }
        Assert.NotEmpty(tables);

        // Find a table that actually has data
        string? dataTable = null;
        foreach (var t in tables)
        {
            using var countCmd = dbConn.CreateCommand();
            countCmd.CommandText = $"SELECT COUNT(*) FROM [{t}]";
            var count = Convert.ToInt64(countCmd.ExecuteScalar());
            if (count > 0) { dataTable = t; break; }
        }
        Assert.NotNull(dataTable);

        // Read the row
        using var cmd = dbConn.CreateCommand();
        cmd.CommandText = $"SELECT * FROM [{dataTable}] LIMIT 1";
        using var reader = cmd.ExecuteReader();
        Assert.True(reader.Read());

        // Collect all string values from the row
        var rawValues = new List<string>();
        for (int i = 0; i < reader.FieldCount; i++)
        {
            if (!reader.IsDBNull(i))
                rawValues.Add(reader.GetValue(i)?.ToString() ?? "");
        }

        // Plain text "SecretName" and "secret@test.com" should NOT appear in raw DB
        Assert.DoesNotContain(rawValues, v => v == "SecretName");
        Assert.DoesNotContain(rawValues, v => v == "secret@test.com");
    }

    #region Test Models

    public class Customer
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public List<Order> Orders { get; set; } = [];
    }

    public class Order
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public DateTime OrderDate { get; set; }
        public decimal Total { get; set; }
        public Customer Customer { get; set; } = null!;
    }

    public class Product
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int Quantity { get; set; }
        public bool IsActive { get; set; }
    }

    public class TestDbContext : DbContext
    {
        public TestDbContext(DbContextOptions<TestDbContext> options) : base(options) { }

        public DbSet<Customer> Customers => Set<Customer>();
        public DbSet<Order> Orders => Set<Order>();
        public DbSet<Product> Products => Set<Product>();
    }

    // Join table models — simulates Identity's UserRole scenario
    public class Student
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public List<StudentCourse> StudentCourses { get; set; } = [];
    }

    public class Course
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public List<StudentCourse> StudentCourses { get; set; } = [];
    }

    // 100% PK/FK entity — like UserRole
    public class StudentCourse
    {
        public int StudentId { get; set; }
        public int CourseId { get; set; }
        public Student Student { get; set; } = null!;
        public Course Course { get; set; } = null!;
    }

    public class JoinTestDbContext : DbContext
    {
        public JoinTestDbContext(DbContextOptions<JoinTestDbContext> options) : base(options) { }

        public DbSet<Student> Students => Set<Student>();
        public DbSet<Course> Courses => Set<Course>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<StudentCourse>(e =>
            {
                e.HasKey(sc => new { sc.StudentId, sc.CourseId });
                e.HasOne(sc => sc.Student).WithMany(s => s.StudentCourses).HasForeignKey(sc => sc.StudentId);
                e.HasOne(sc => sc.Course).WithMany(c => c.StudentCourses).HasForeignKey(sc => sc.CourseId);
            });
        }
    }

    #endregion
}
