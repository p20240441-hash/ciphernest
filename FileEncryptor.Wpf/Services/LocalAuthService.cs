using System.Collections.Generic;
using System.IO;
using Microsoft.Data.Sqlite;

namespace FileEncryptor.Wpf.Services;

public sealed record AuthUser(string Email, long CreatedAt, string? FirstName = null, string? LastName = null);

public sealed class LocalAuthService
{
    private readonly string _dbPath;

    public LocalAuthService(string? dbPath = null)
    {
        _dbPath = dbPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "file-encryptor",
            "accounts.db");
    }

    public string DatabasePath => _dbPath;

    private static void MigrateUsersTable(SqliteConnection conn)
    {
        var cols = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = "PRAGMA table_info(users)";
            using var r = cmd.ExecuteReader();
            while (r.Read())
                cols.Add(r.GetString(1));
        }

        if (!cols.Contains("first_name"))
        {
            using var alter = conn.CreateCommand();
            alter.CommandText = "ALTER TABLE users ADD COLUMN first_name TEXT NOT NULL DEFAULT ''";
            alter.ExecuteNonQuery();
        }

        if (!cols.Contains("last_name"))
        {
            using var alter = conn.CreateCommand();
            alter.CommandText = "ALTER TABLE users ADD COLUMN last_name TEXT NOT NULL DEFAULT ''";
            alter.ExecuteNonQuery();
        }
    }

    private SqliteConnection Connect()
    {
        var dir = Path.GetDirectoryName(_dbPath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);

        var conn = new SqliteConnection($"Data Source={_dbPath}");
        conn.Open();
        using (var cmd = conn.CreateCommand())
        {
            cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS users (
                    email TEXT PRIMARY KEY,
                    password_hash TEXT NOT NULL,
                    created_at INTEGER NOT NULL
                )
                """;
            cmd.ExecuteNonQuery();
        }

        MigrateUsersTable(conn);

        return conn;
    }

    public static string NormalizeEmail(string email) => (email ?? "").Trim().ToLowerInvariant();

    public AuthUser Register(string email, string password, string? firstName = null, string? lastName = null)
    {
        var emailN = NormalizeEmail(email);
        password ??= "";
        if (string.IsNullOrEmpty(emailN))
            throw new InvalidOperationException("Email is required.");
        if (string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Password is required.");
        if (password.Length < 8)
            throw new InvalidOperationException("Password must be at least 8 characters.");

        var fn = (firstName ?? "").Trim();
        var ln = (lastName ?? "").Trim();

        using var conn = Connect();
        using (var check = conn.CreateCommand())
        {
            check.CommandText = "SELECT email FROM users WHERE email = @e";
            check.Parameters.AddWithValue("@e", emailN);
            if (check.ExecuteScalar() is not null)
                throw new InvalidOperationException("An account with this email already exists.");
        }

        var hash = WerkzeugPasswordHasher.GeneratePasswordHash(password);
        var createdAt = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        using (var ins = conn.CreateCommand())
        {
            ins.CommandText = """
                INSERT INTO users (email, password_hash, created_at, first_name, last_name)
                VALUES (@e, @h, @c, @fn, @ln)
                """;
            ins.Parameters.AddWithValue("@e", emailN);
            ins.Parameters.AddWithValue("@h", hash);
            ins.Parameters.AddWithValue("@c", createdAt);
            ins.Parameters.AddWithValue("@fn", fn);
            ins.Parameters.AddWithValue("@ln", ln);
            ins.ExecuteNonQuery();
        }

        return new AuthUser(emailN, createdAt, string.IsNullOrEmpty(fn) ? null : fn, string.IsNullOrEmpty(ln) ? null : ln);
    }

    public AuthUser Login(string email, string password)
    {
        var emailN = NormalizeEmail(email);
        password ??= "";
        if (string.IsNullOrEmpty(emailN) || string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Email and password are required.");

        using var conn = Connect();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT email, password_hash, created_at, first_name, last_name
            FROM users WHERE email = @e
            """;
        cmd.Parameters.AddWithValue("@e", emailN);

        using var reader = cmd.ExecuteReader();
        if (!reader.Read())
            throw new InvalidOperationException("Invalid email or password.");

        var storedHash = reader.GetString(1);
        if (!WerkzeugPasswordHasher.CheckPasswordHash(storedHash, password))
            throw new InvalidOperationException("Invalid email or password.");

        var emailOut = reader.GetString(0);
        var createdAt = reader.GetInt64(2);
        var fn = reader.IsDBNull(3) ? null : reader.GetString(3);
        var ln = reader.IsDBNull(4) ? null : reader.GetString(4);
        if (string.IsNullOrWhiteSpace(fn)) fn = null;
        if (string.IsNullOrWhiteSpace(ln)) ln = null;

        return new AuthUser(emailOut, createdAt, fn, ln);
    }

    /// <summary>Whether a row exists for this normalized email.</summary>
    public bool EmailExists(string email)
    {
        var emailN = NormalizeEmail(email);
        if (string.IsNullOrEmpty(emailN))
            return false;
        using var conn = Connect();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "SELECT 1 FROM users WHERE email = @e LIMIT 1";
        cmd.Parameters.AddWithValue("@e", emailN);
        return cmd.ExecuteScalar() is not null;
    }

    /// <summary>Replace password hash (e.g. after website verified the same password).</summary>
    public void UpdatePassword(string email, string password)
    {
        var emailN = NormalizeEmail(email);
        password ??= "";
        if (string.IsNullOrEmpty(emailN))
            throw new InvalidOperationException("Email is required.");
        if (string.IsNullOrEmpty(password))
            throw new InvalidOperationException("Password is required.");
        if (password.Length < 8)
            throw new InvalidOperationException("Password must be at least 8 characters.");

        var hash = WerkzeugPasswordHasher.GeneratePasswordHash(password);
        using var conn = Connect();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "UPDATE users SET password_hash = @h WHERE email = @e";
        cmd.Parameters.AddWithValue("@h", hash);
        cmd.Parameters.AddWithValue("@e", emailN);
        if (cmd.ExecuteNonQuery() == 0)
            throw new InvalidOperationException("No local account to update.");
    }
}

