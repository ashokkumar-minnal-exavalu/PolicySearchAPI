using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PolicySearchApi.Common;
using PolicySearchApi.Infrastructure.Configuration;
using PolicySearchApi.Models;

namespace PolicySearchApi.Infrastructure.Ods;

/// <summary>
/// Production <see cref="IOdsReadStore"/> backed by Azure SQL via Microsoft.Data.SqlClient.
/// Authentication uses the app's Managed Identity — no passwords in the connection string.
/// </summary>
/// <remarks>
/// <b>Template guide</b>: every method follows the same four-step pattern:
///   1. <c>OpenConnectionAsync()</c> — authenticated SQL connection.
///   2. Build a parameterised <c>SqlCommand</c> (NEVER concatenate user input into SQL).
///   3. Execute the reader; map rows to model records.
///   4. Catch <c>SqlException</c> → wrap as <see cref="UpstreamException"/> so callers
///      see a uniform exception type.
///
/// <b>To adapt for a new client</b>:
///   • Replace the SQL text (table/column names or stored-proc names) in each method.
///   • Adjust the row-mapping code to match the client's schema.
///   • The connection, auth, resilience, and error wrapping stay unchanged.
///
/// Registered ONLY when <c>UseMockData = false</c> (see Program.cs).
/// </remarks>
public sealed class SqlOdsReadStore : IOdsReadStore
{
  private readonly OdsOptions _options;
  private readonly ILogger<SqlOdsReadStore> _logger;

  public SqlOdsReadStore(IOptions<OdsOptions> options, ILogger<SqlOdsReadStore> logger)
  {
    _options = options.Value;
    _logger  = logger;
  }

  // ── Connection ─────────────────────────────────────────────────────────────

  /// <summary>
  /// Opens an AAD-authenticated SQL connection.
  /// <c>ActiveDirectoryDefault</c> resolves to Managed Identity in Azure,
  /// or the developer's Azure CLI / VS sign-in locally — no password required.
  /// </summary>
  private async Task<SqlConnection> OpenConnectionAsync(CancellationToken cancellationToken)
  {
    var builder = new SqlConnectionStringBuilder(_options.ConnectionString)
    {
      Authentication = SqlAuthenticationMethod.ActiveDirectoryDefault,
      Encrypt         = true
    };

    var connection = new SqlConnection(builder.ConnectionString);
    await connection.OpenAsync(cancellationToken);
    return connection;
  }

  /// <summary>Creates a <see cref="SqlCommand"/> with the configured timeout.</summary>
  private SqlCommand BuildCommand(string sql, SqlConnection connection)
  {
    var cmd = new SqlCommand(sql, connection)
    {
      CommandTimeout = _options.CommandTimeoutSeconds
    };
    return cmd;
  }

  // ── Policy ─────────────────────────────────────────────────────────────────

  /// <inheritdoc />
  /// <remarks>*** WORKED EXAMPLE *** — copy this four-step pattern into the methods below.</remarks>
  public async Task<Policy?> GetPolicyAsync(string policyId, CancellationToken cancellationToken)
  {
    try
    {
      await using SqlConnection connection = await OpenConnectionAsync(cancellationToken);

      // TODO(client): replace table/column names if the client schema differs.
      const string sql = """
        SELECT PolicyId, PolicyNumber, Status, ProductLine, InsuredName,
               EffectiveDate, ExpirationDate, Premium
        FROM   dbo.Policy
        WHERE  PolicyId = @PolicyId;
        """;

      await using SqlCommand command = BuildCommand(sql, connection);
      command.Parameters.Add("@PolicyId", System.Data.SqlDbType.NVarChar, 50).Value = policyId;

      await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
      if (!await reader.ReadAsync(cancellationToken)) return null;

      return MapPolicy(reader);
    }
    catch (SqlException ex)
    {
      _logger.LogError(ex, "ODS query failed for policy {PolicyId}.", policyId);
      throw new UpstreamException("Failed to read policy from ODS.", ex);
    }
  }

  // ── Coverages ──────────────────────────────────────────────────────────────

  /// <inheritdoc />
  public async Task<IReadOnlyList<Coverage>?> GetCoveragesAsync(string policyId, CancellationToken cancellationToken)
  {
    try
    {
      await using SqlConnection connection = await OpenConnectionAsync(cancellationToken);

      // TODO(client): replace with the client's coverage table / stored-proc name.
      const string sql = """
        SELECT CoverageCode, CoverageName, Limit, Deductible, IsOptional
        FROM   dbo.Coverage
        WHERE  PolicyId = @PolicyId
        ORDER BY CoverageCode;
        """;

      await using SqlCommand command = BuildCommand(sql, connection);
      command.Parameters.Add("@PolicyId", System.Data.SqlDbType.NVarChar, 50).Value = policyId;

      await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
      var result = new List<Coverage>();
      while (await reader.ReadAsync(cancellationToken))
      {
        result.Add(MapCoverage(reader));
      }

      return result.Count > 0 ? result : null;
    }
    catch (SqlException ex)
    {
      _logger.LogError(ex, "ODS query failed for coverages of policy {PolicyId}.", policyId);
      throw new UpstreamException("Failed to read coverages from ODS.", ex);
    }
  }

  // ── Optional Coverages ─────────────────────────────────────────────────────

  /// <inheritdoc />
  public async Task<IReadOnlyList<OptionalCoverage>?> GetOptionalCoveragesAsync(string policyId, CancellationToken cancellationToken)
  {
    try
    {
      await using SqlConnection connection = await OpenConnectionAsync(cancellationToken);

      // TODO(client): replace with the client's optional-coverage table name.
      const string sql = """
        SELECT CoverageCode, CoverageName, AdditionalPremium, IsSelected
        FROM   dbo.OptionalCoverage
        WHERE  PolicyId = @PolicyId
        ORDER BY CoverageCode;
        """;

      await using SqlCommand command = BuildCommand(sql, connection);
      command.Parameters.Add("@PolicyId", System.Data.SqlDbType.NVarChar, 50).Value = policyId;

      await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
      var result = new List<OptionalCoverage>();
      while (await reader.ReadAsync(cancellationToken))
      {
        result.Add(MapOptionalCoverage(reader));
      }

      return result.Count > 0 ? result : null;
    }
    catch (SqlException ex)
    {
      _logger.LogError(ex, "ODS query failed for optional coverages of policy {PolicyId}.", policyId);
      throw new UpstreamException("Failed to read optional coverages from ODS.", ex);
    }
  }

  // ── Search ─────────────────────────────────────────────────────────────────

  /// <inheritdoc />
  public async Task<PolicySearchResult> SearchAsync(PolicySearchRequest request, CancellationToken cancellationToken)
  {
    try
    {
      await using SqlConnection connection = await OpenConnectionAsync(cancellationToken);

      // "Match-type query routing" from the diagram: each branch uses the optimal index.
      // TODO(client): validate that the WHERE clauses align with available ODS indexes.
      string whereClause = request.MatchType switch
      {
        PolicyMatchType.PolicyNumber => "PolicyNumber = @Criteria",
        PolicyMatchType.InsuredName  => "InsuredName  LIKE '%' + @Criteria + '%'",
        PolicyMatchType.Broker       => "BrokerId     = @Criteria",
        _                            => "1=0"   // should not reach here (validated in controller)
      };

      string criteria = request.MatchType switch
      {
        PolicyMatchType.PolicyNumber => request.PolicyNumber!,
        PolicyMatchType.InsuredName  => request.InsuredName!,
        PolicyMatchType.Broker       => request.BrokerId!,
        _                            => string.Empty
      };

      // Count query (total for paging metadata).
      string countSql = $"""
        SELECT COUNT(*) FROM dbo.Policy WHERE {whereClause};
        """;

      await using SqlCommand countCmd = BuildCommand(countSql, connection);
      countCmd.Parameters.Add("@Criteria", System.Data.SqlDbType.NVarChar, 256).Value = criteria;
      int totalCount = (int)(await countCmd.ExecuteScalarAsync(cancellationToken))!;

      // Data query with OFFSET / FETCH paging.
      // TODO(client): adjust ORDER BY to match your preferred default sort.
      string dataSql = $"""
        SELECT PolicyId, PolicyNumber, InsuredName, Status
        FROM   dbo.Policy
        WHERE  {whereClause}
        ORDER BY PolicyNumber
        OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
        """;

      await using SqlCommand dataCmd = BuildCommand(dataSql, connection);
      dataCmd.Parameters.Add("@Criteria",  System.Data.SqlDbType.NVarChar, 256).Value = criteria;
      dataCmd.Parameters.Add("@Offset",    System.Data.SqlDbType.Int).Value = (request.Page - 1) * request.PageSize;
      dataCmd.Parameters.Add("@PageSize",  System.Data.SqlDbType.Int).Value = request.PageSize;

      await using SqlDataReader reader = await dataCmd.ExecuteReaderAsync(cancellationToken);
      var items = new List<PolicySearchItem>();
      while (await reader.ReadAsync(cancellationToken))
      {
        items.Add(new PolicySearchItem(
          PolicyId:    reader.GetString(reader.GetOrdinal("PolicyId")),
          PolicyNumber: reader.GetString(reader.GetOrdinal("PolicyNumber")),
          InsuredName:  reader.GetString(reader.GetOrdinal("InsuredName")),
          Status:       reader.GetString(reader.GetOrdinal("Status"))));
      }

      return new PolicySearchResult(items, request.Page, request.PageSize, totalCount);
    }
    catch (SqlException ex)
    {
      _logger.LogError(ex, "ODS search failed for match type {MatchType}.", request.MatchType);
      throw new UpstreamException("Failed to search policies in ODS.", ex);
    }
  }

  // ── Reference Data ─────────────────────────────────────────────────────────

  /// <inheritdoc />
  public async Task<IReadOnlyList<ReferenceItem>?> GetReferenceAsync(string domain, CancellationToken cancellationToken)
  {
    try
    {
      await using SqlConnection connection = await OpenConnectionAsync(cancellationToken);

      // TODO(client): replace with the client's reference-data table name.
      const string sql = """
        SELECT Code, Value, Description
        FROM   dbo.ReferenceData
        WHERE  Domain = @Domain
        ORDER BY Code;
        """;

      await using SqlCommand command = BuildCommand(sql, connection);
      command.Parameters.Add("@Domain", System.Data.SqlDbType.NVarChar, 128).Value = domain;

      await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
      var result = new List<ReferenceItem>();
      while (await reader.ReadAsync(cancellationToken))
      {
        result.Add(new ReferenceItem(
          Code:        reader.GetString(reader.GetOrdinal("Code")),
          Value:       reader.GetString(reader.GetOrdinal("Value")),
          Description: reader.IsDBNull(reader.GetOrdinal("Description"))
                         ? null
                         : reader.GetString(reader.GetOrdinal("Description"))));
      }

      return result.Count > 0 ? result : null;
    }
    catch (SqlException ex)
    {
      _logger.LogError(ex, "ODS query failed for reference domain '{Domain}'.", domain);
      throw new UpstreamException("Failed to read reference data from ODS.", ex);
    }
  }

  // ── Private row mappers ────────────────────────────────────────────────────

  private static Policy MapPolicy(SqlDataReader r) => new(
    PolicyId:       r.GetString(r.GetOrdinal("PolicyId")),
    PolicyNumber:   r.GetString(r.GetOrdinal("PolicyNumber")),
    Status:         r.GetString(r.GetOrdinal("Status")),
    ProductLine:    r.GetString(r.GetOrdinal("ProductLine")),
    InsuredName:    r.GetString(r.GetOrdinal("InsuredName")),
    EffectiveDate:  DateOnly.FromDateTime(r.GetDateTime(r.GetOrdinal("EffectiveDate"))),
    ExpirationDate: DateOnly.FromDateTime(r.GetDateTime(r.GetOrdinal("ExpirationDate"))),
    Premium:        r.GetDecimal(r.GetOrdinal("Premium")));

  private static Coverage MapCoverage(SqlDataReader r) => new(
    CoverageCode: r.GetString(r.GetOrdinal("CoverageCode")),
    Description:  r.GetString(r.GetOrdinal("CoverageName")),
    Limit:        r.GetDecimal(r.GetOrdinal("Limit")),
    Deductible:   r.GetDecimal(r.GetOrdinal("Deductible")),
    IsOptional:   r.GetBoolean(r.GetOrdinal("IsOptional")));

  private static OptionalCoverage MapOptionalCoverage(SqlDataReader r) => new(
    CoverageCode:      r.GetString(r.GetOrdinal("CoverageCode")),
    Description:       r.GetString(r.GetOrdinal("CoverageName")),
    AdditionalPremium: r.GetDecimal(r.GetOrdinal("AdditionalPremium")),
    IsSelected:        r.GetBoolean(r.GetOrdinal("IsSelected")));
}
