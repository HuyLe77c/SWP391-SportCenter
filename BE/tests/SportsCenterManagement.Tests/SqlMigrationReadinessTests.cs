using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SportsCenterManagement.Domain.Entities;
using SportsCenterManagement.Infrastructure.Persistence;

namespace SportsCenterManagement.Tests;

public sealed partial class SqlServerSpecificationTests
{
    // §21.11 and §23.14: real migration forward/down/reapply; preservation of pre-update data.
    [Fact]
    public async Task EfMigrationsCreateRollbackAndReapplyWithoutLosingExistingBusinessRows()
    {
        var migrationDb=databaseName+"M";
        var cs=new SqlConnectionStringBuilder(connectionString){InitialCatalog=migrationDb};
        await using var db=new SportsCenterDbContext(new DbContextOptionsBuilder<SportsCenterDbContext>().UseSqlServer(cs.ConnectionString).Options);
        try
        {
            Assert.False(db.Database.HasPendingModelChanges());
            await db.Database.MigrateAsync();
            var applied=(await db.Database.GetAppliedMigrationsAsync()).ToArray();Assert.Equal(db.Database.GetMigrations().Count(),applied.Length);
            var id=Guid.NewGuid();
            db.Members.Add(new Member {MemberId=id,MemberNumber="MIGRATE-KEEP",FullName="Migration synthetic row",PhoneNumber="0900000088"});
            await db.SaveChangesAsync();
            var migrator=db.GetService<IMigrator>();
            await migrator.MigrateAsync(applied[0]);
            Assert.Single(await db.Database.GetAppliedMigrationsAsync());
            Assert.True(await db.Members.AsNoTracking().AnyAsync(x=>x.MemberId==id));
            await db.Database.MigrateAsync();
            Assert.Equal(applied.Length,(await db.Database.GetAppliedMigrationsAsync()).Count());
            Assert.True(await db.Members.AsNoTracking().AnyAsync(x=>x.MemberId==id));
            // Only this disposable database is reset to migration0.
            await migrator.MigrateAsync("0");
            Assert.Empty(await db.Database.GetAppliedMigrationsAsync());
            await db.Database.MigrateAsync();
            Assert.Empty(await db.Members.ToListAsync());
        }
        finally
        {
            await DropOwnedDatabaseAsync(migrationDb);
        }
    }

    // §22.9: verify an actual SQL backup can restore a business row, not just that BACKUP returns OK.
    [Fact]
    public async Task SqlBackupCanRestoreIntoAnotherIsolatedDatabase()
    {
        var restoredDb=databaseName+"R";string? backupPath=null;
        await using var sql=new SqlConnection(connectionString);await sql.OpenAsync();
        try
        {
            await new SqlCommand("INSERT dbo.Members(MemberId,MemberNumber,FullName,PhoneNumber) VALUES(NEWID(),'RESTORE-KEEP','Backup synthetic row','0900000077')",sql).ExecuteNonQueryAsync();
            var directory=(string)(await new SqlCommand("SELECT CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultBackupPath'))",sql).ExecuteScalarAsync())!;
            backupPath=Path.Combine(directory,databaseName+".bak");
            await using(var backup=new SqlCommand($"BACKUP DATABASE [{databaseName}] TO DISK=@file WITH INIT, CHECKSUM",sql){CommandTimeout=60})
            {
                backup.Parameters.AddWithValue("@file",backupPath);await backup.ExecuteNonQueryAsync();
            }
            await using(var verify=new SqlCommand("RESTORE VERIFYONLY FROM DISK=@file WITH CHECKSUM",sql){CommandTimeout=60})
            {
                verify.Parameters.AddWithValue("@file",backupPath);await verify.ExecuteNonQueryAsync();
            }
            var files=new List<(string Logical,string Physical)>();
            await using(var cmd=new SqlCommand("SELECT name,physical_name FROM sys.database_files",sql))
            await using(var reader=await cmd.ExecuteReaderAsync())
            {while(await reader.ReadAsync()) files.Add((reader.GetString(0),reader.GetString(1)));}
            await using(var masterSql=new SqlConnection(masterConnectionString))
            {
                await masterSql.OpenAsync();
                var moves=string.Join(",",files.Select((f,i)=>$"MOVE '{f.Logical.Replace("'","''",StringComparison.Ordinal)}' TO @f{i}"));
                await using var restore=new SqlCommand($"RESTORE DATABASE [{restoredDb}] FROM DISK=@backup WITH {moves}, RECOVERY",masterSql){CommandTimeout=60};
                restore.Parameters.AddWithValue("@backup",backupPath);
                for(var i=0;i<files.Count;i++)restore.Parameters.AddWithValue($"@f{i}",Path.Combine(Path.GetDirectoryName(files[i].Physical)!,restoredDb+"_"+i+Path.GetExtension(files[i].Physical)));
                await restore.ExecuteNonQueryAsync();
            }
            var cs=new SqlConnectionStringBuilder(connectionString){InitialCatalog=restoredDb};
            await using var restored=new SqlConnection(cs.ConnectionString);await restored.OpenAsync();
            Assert.Equal(1,(int)(await new SqlCommand("SELECT COUNT(*) FROM dbo.Members WHERE MemberNumber='RESTORE-KEEP'",restored).ExecuteScalarAsync())!);
            output.WriteLine("BACKUP CHECKSUM, VERIFYONLY, RESTORE and persisted synthetic row validated.");
        }
        finally
        {
            await DropOwnedDatabaseAsync(restoredDb);
            if(backupPath is not null && File.Exists(backupPath)) File.Delete(backupPath);
        }
    }

    private async Task DropOwnedDatabaseAsync(string name)
    {
        if(!System.Text.RegularExpressions.Regex.IsMatch(name,@"^SportsCenterSpecAudit_[a-f0-9]{32}[MR]$"))throw new InvalidOperationException("Unsafe cleanup target.");
        await using var sql=new SqlConnection(masterConnectionString);await sql.OpenAsync();
        await new SqlCommand($"IF DB_ID('{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{name}]; END",sql){CommandTimeout=30}.ExecuteNonQueryAsync();
    }
}
