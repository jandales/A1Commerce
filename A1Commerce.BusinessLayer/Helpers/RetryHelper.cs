using A1Commerce.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace A1Commerce.BusinessLayer.Helpers
{
    public static class RetryHelper
    {
        private const int Deadlock = 1205;
        private const int UniqueIndexViolation = 2601;
        private const int UniqueConstraintViolation = 2627;
        private const int MaxAttempts = 3;

        public static async Task<T> RetryOnConflictAsync<T>(I25DbContext context, Func<Task<T>> action)
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    return await action();
                }
                catch (Exception ex) when (attempt < MaxAttempts && IsRetryable(ex))
                {
                    context.ChangeTracker.Clear();
                }
            }
        }

        private static bool IsRetryable(Exception ex)
        {
            switch (ex)
            {
                case DbUpdateConcurrencyException:
                    return true;
                case DbUpdateException { InnerException: SqlException sql }:
                    return IsRetryableSql(sql);
                case SqlException sql:
                    return IsRetryableSql(sql);
                default:
                    return false;
            }
        }

        private static bool IsRetryableSql(SqlException sql)
        {
            return sql.Number is Deadlock or UniqueIndexViolation or UniqueConstraintViolation;
        }
    }
}
