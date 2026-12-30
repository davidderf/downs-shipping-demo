using System.Data;
using Microsoft.Data.SqlClient;

namespace Downs.Database.Config;

/// <summary>
/// Lets the API's Azure identity read and change data, and nothing more. This is SQL text because
/// EF Core can't manage database users. These statements don't accept parameters for a name or an
/// ID, so each batch takes them as parameters and has the server quote them.
/// </summary>
internal static class ApiDatabaseAccess
{
    // The ID links the user to the Azure identity. A recreated identity has the same name but a new
    // ID, so its old user no longer works. TYPE = E creates the user without looking it up in Entra.
    private const string EnsureUserSql = """
        DECLARE @existingSid varbinary(85) =
            (SELECT sid FROM sys.database_principals WHERE name = @userName);
        IF @existingSid = @sid RETURN;

        DECLARE @quotedName nvarchar(258) = QUOTENAME(@userName);
        DECLARE @statement nvarchar(max);

        SET XACT_ABORT ON;
        BEGIN TRANSACTION;
        IF @existingSid IS NOT NULL
        BEGIN
            SET @statement = N'DROP USER ' + @quotedName;
            EXEC sys.sp_executesql @statement;
        END;
        SET @statement = N'CREATE USER ' + @quotedName
            + N' WITH SID = ' + CONVERT(varchar(34), @sid, 1) + N', TYPE = E';
        EXEC sys.sp_executesql @statement;
        COMMIT TRANSACTION;
        """;

    private const string SetRolesSql = """
        DECLARE @quotedName nvarchar(258) = QUOTENAME(@userName);
        DECLARE @statement nvarchar(max) =
            (
                SELECT STRING_AGG(
                    CAST(N'ALTER ROLE ' + QUOTENAME(role.name) + N' DROP MEMBER ' + @quotedName
                        AS nvarchar(max)),
                    N'; ')
                FROM sys.database_role_members AS membership
                JOIN sys.database_principals AS role
                    ON role.principal_id = membership.role_principal_id
                JOIN sys.database_principals AS member
                    ON member.principal_id = membership.member_principal_id
                WHERE member.name = @userName
                    AND role.name NOT IN (N'db_datareader', N'db_datawriter')
            );

        SET XACT_ABORT ON;
        BEGIN TRANSACTION;
        IF @statement IS NOT NULL EXEC sys.sp_executesql @statement;
        SET @statement = N'ALTER ROLE db_datareader ADD MEMBER ' + @quotedName
            + N'; ALTER ROLE db_datawriter ADD MEMBER ' + @quotedName;
        EXEC sys.sp_executesql @statement;
        COMMIT TRANSACTION;
        """;

    public static async Task EnsureUserAsync(
        SqlConnection connection,
        string userName,
        Guid clientId,
        CancellationToken cancellationToken
    )
    {
        await using var command = CreateCommand(connection, EnsureUserSql, userName);
        command.Parameters.Add("@sid", SqlDbType.VarBinary, 16).Value = clientId.ToByteArray();
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <summary>Makes db_datareader and db_datawriter the user's only roles.</summary>
    public static async Task SetRolesAsync(
        SqlConnection connection,
        string userName,
        CancellationToken cancellationToken
    )
    {
        await using var command = CreateCommand(connection, SetRolesSql, userName);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static SqlCommand CreateCommand(SqlConnection connection, string sql, string userName)
    {
        var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@userName", SqlDbType.NVarChar, 128).Value = userName;
        return command;
    }
}
