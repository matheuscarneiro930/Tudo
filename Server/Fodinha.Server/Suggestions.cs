using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Fodinha.Net;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Fodinha.Server
{
    /// <summary>Sugestão mandada por um jogador (Configurações → Enviar sugestão). Só o dono do jogo lê, no painel.</summary>
    public sealed class Suggestion
    {
        public long Id;
        public string AccountId = "";
        /// <summary>Apelido na hora em que mandou.</summary>
        public string Name = "";
        public string Text = "";
        /// <summary>De onde mandou: "android", "site-pc"... (ver <see cref="Metric.Platforms"/>).</summary>
        public string Platform = "";
        public DateTime CreatedAt;
    }

    /// <summary>Para onde o servidor manda as sugestões (o laço do jogo nunca espera o banco).</summary>
    public interface ISuggestionSink
    {
        void Add(Suggestion suggestion);
        /// <summary>Conta excluída: as sugestões dela também somem (LGPD, e a página de exclusão promete "tudo da conta").</summary>
        void ForgetAccount(string accountId);
    }

    /// <summary>Sem destino (testes que não olham sugestões).</summary>
    public sealed class NoSuggestions : ISuggestionSink
    {
        public static readonly NoSuggestions Instance = new NoSuggestions();
        public void Add(Suggestion suggestion) { }
        public void ForgetAccount(string accountId) { }
    }

    /// <summary>Limpeza do texto da sugestão: sem caracteres invisíveis, sem "texto zalgo", no máximo 500 caracteres.</summary>
    public static class SuggestionText
    {
        public const int MaxLength = SuggestionMsg.MaxLength;
        public const int MinLength = SuggestionMsg.MinLength;

        /// <summary>
        /// Devolve o texto limpo (pode ficar vazio). Mantém acentos, emojis e quebras de linha (no máximo uma linha em
        /// branco seguida); tira controles, invisíveis, inversão de texto e pedaços de emoji quebrados.
        /// </summary>
        public static string Clean(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            // Muito maior que o limite: nem olha o resto (o app não deixa passar de 500).
            if (text.Length > MaxLength * 4) text = text.Substring(0, MaxLength * 4);
            text = text.Replace("\r\n", "\n").Replace('\r', '\n');

            var sb = new StringBuilder(Math.Min(text.Length, MaxLength));
            int marks = 0, newlines = 0;
            bool space = false;
            foreach (var rune in text.EnumerateRunes())
            {
                var r = rune;
                var cat = Rune.GetUnicodeCategory(r);
                if (r.Value == '\n' || cat == UnicodeCategory.LineSeparator || cat == UnicodeCategory.ParagraphSeparator)
                {
                    TrimEndSpaces(sb);
                    space = false;
                    if (sb.Length > 0 && ++newlines <= 2) sb.Append('\n');
                    continue;
                }
                if (r.Value == '\t' || cat == UnicodeCategory.SpaceSeparator)
                {
                    space = sb.Length > 0 && sb[sb.Length - 1] != '\n';
                    continue;
                }
                if (r == Rune.ReplacementChar || cat == UnicodeCategory.Control || cat == UnicodeCategory.Format ||
                    cat == UnicodeCategory.PrivateUse || cat == UnicodeCategory.OtherNotAssigned || cat == UnicodeCategory.Surrogate)
                    continue;
                if (cat == UnicodeCategory.NonSpacingMark || cat == UnicodeCategory.EnclosingMark)
                {
                    if (++marks > 2) continue; // acentos empilhados
                }
                else marks = 0;

                int extra = (space ? 1 : 0) + r.Utf16SequenceLength;
                if (sb.Length + extra > MaxLength) break;
                if (space) sb.Append(' ');
                space = false;
                newlines = 0;
                sb.Append(r.ToString());
            }
            return sb.ToString().Trim();
        }

        private static void TrimEndSpaces(StringBuilder sb)
        {
            while (sb.Length > 0 && sb[sb.Length - 1] == ' ') sb.Length--;
        }
    }

    /// <summary>Onde as sugestões ficam guardadas.</summary>
    public interface ISuggestionStore
    {
        Task AddAsync(Suggestion suggestion, CancellationToken ct = default);
        /// <summary>As mais novas primeiro. <paramref name="max"/> &lt;= 0: todas (até <see cref="SuggestionRules.MaxDownload"/>).</summary>
        Task<List<Suggestion>> ListAsync(int max, CancellationToken ct = default);
        Task<int> CountAsync(CancellationToken ct = default);
        Task<bool> DeleteAsync(long id, CancellationToken ct = default);
        Task DeleteByAccountAsync(string accountId, CancellationToken ct = default);
    }

    public static class SuggestionRules
    {
        /// <summary>Sugestões mais velhas que isso são apagadas sozinhas (LGPD: não guardar além do necessário).</summary>
        public const int RetentionDays = 365;
        /// <summary>Máximo de linhas na planilha baixada.</summary>
        public const int MaxDownload = 50000;
    }

    /// <summary>Sem banco (testes / desenvolvimento): somem quando o servidor reinicia.</summary>
    public sealed class MemorySuggestionStore : ISuggestionStore
    {
        private readonly List<Suggestion> items = new List<Suggestion>();
        private long lastId;

        public Task AddAsync(Suggestion s, CancellationToken ct = default)
        {
            lock (items)
            {
                var copy = Copy(s);
                copy.Id = ++lastId;
                if (copy.CreatedAt == default) copy.CreatedAt = DateTime.UtcNow;
                items.Add(copy);
                var limit = DateTime.UtcNow.AddDays(-SuggestionRules.RetentionDays);
                items.RemoveAll(x => x.CreatedAt < limit);
            }
            return Task.CompletedTask;
        }

        public Task<List<Suggestion>> ListAsync(int max, CancellationToken ct = default)
        {
            lock (items)
            {
                int take = max > 0 ? max : SuggestionRules.MaxDownload;
                return Task.FromResult(items.OrderByDescending(x => x.Id).Take(take).Select(Copy).ToList());
            }
        }

        public Task<int> CountAsync(CancellationToken ct = default)
        {
            lock (items) return Task.FromResult(items.Count);
        }

        public Task<bool> DeleteAsync(long id, CancellationToken ct = default)
        {
            lock (items) return Task.FromResult(items.RemoveAll(x => x.Id == id) > 0);
        }

        public Task DeleteByAccountAsync(string accountId, CancellationToken ct = default)
        {
            lock (items) items.RemoveAll(x => x.AccountId == accountId);
            return Task.CompletedTask;
        }

        private static Suggestion Copy(Suggestion s) => new Suggestion
        {
            Id = s.Id, AccountId = s.AccountId, Name = s.Name, Text = s.Text, Platform = s.Platform, CreatedAt = s.CreatedAt
        };
    }

    /// <summary>PostgreSQL (o mesmo banco das contas, variável DATABASE_URL).</summary>
    public sealed class PostgresSuggestionStore : ISuggestionStore
    {
        private readonly string connectionString;
        private readonly SemaphoreSlim tableGate = new SemaphoreSlim(1, 1);
        private volatile bool ready;

        public PostgresSuggestionStore(string databaseUrl)
        {
            connectionString = PostgresAccountStore.ToConnectionString(databaseUrl);
        }

        private async Task<NpgsqlConnection> OpenAsync(CancellationToken ct)
        {
            var conn = new NpgsqlConnection(connectionString);
            try
            {
                await conn.OpenAsync(ct);
                if (!ready) await EnsureTableAsync(conn, ct);
                return conn;
            }
            catch
            {
                await conn.DisposeAsync(); // não deixa a conexão presa se o banco falhar
                throw;
            }
        }

        /// <summary>Cria a tabela na primeira vez (uma de cada vez: duas criações juntas dariam erro no Postgres).</summary>
        private async Task EnsureTableAsync(NpgsqlConnection conn, CancellationToken ct)
        {
            await tableGate.WaitAsync(ct);
            try
            {
                if (ready) return;
                const string sql = @"
create table if not exists suggestions (
  id bigserial primary key,
  account_id text not null,
  name text not null,
  text text not null,
  platform text not null default '',
  created_at timestamptz not null default now()
);
create index if not exists suggestions_account on suggestions (account_id);";
                await using var cmd = new NpgsqlCommand(sql, conn);
                await cmd.ExecuteNonQueryAsync(ct);
                ready = true;
            }
            finally
            {
                tableGate.Release();
            }
        }

        public async Task AddAsync(Suggestion s, CancellationToken ct = default)
        {
            await using var conn = await OpenAsync(ct);
            await using var cmd = new NpgsqlCommand(
                "insert into suggestions (account_id, name, text, platform, created_at) values (@account, @name, @text, @platform, @created); " +
                "delete from suggestions where created_at < now() - interval '" + SuggestionRules.RetentionDays + " days';", conn);
            cmd.Parameters.AddWithValue("account", s.AccountId ?? "");
            cmd.Parameters.AddWithValue("name", s.Name ?? "");
            cmd.Parameters.AddWithValue("text", s.Text ?? "");
            cmd.Parameters.AddWithValue("platform", s.Platform ?? "");
            cmd.Parameters.AddWithValue("created", DateTime.SpecifyKind(s.CreatedAt == default ? DateTime.UtcNow : s.CreatedAt, DateTimeKind.Utc));
            await cmd.ExecuteNonQueryAsync(ct);
        }

        public async Task<List<Suggestion>> ListAsync(int max, CancellationToken ct = default)
        {
            await using var conn = await OpenAsync(ct);
            await using var cmd = new NpgsqlCommand(
                "select id, account_id, name, text, platform, created_at from suggestions order by id desc limit @max", conn);
            cmd.Parameters.AddWithValue("max", max > 0 ? max : SuggestionRules.MaxDownload);
            var list = new List<Suggestion>();
            await using var r = await cmd.ExecuteReaderAsync(ct);
            while (await r.ReadAsync(ct))
            {
                list.Add(new Suggestion
                {
                    Id = r.GetInt64(0), AccountId = r.GetString(1), Name = r.GetString(2), Text = r.GetString(3),
                    Platform = r.GetString(4), CreatedAt = DateTime.SpecifyKind(r.GetDateTime(5), DateTimeKind.Utc)
                });
            }
            return list;
        }

        public async Task<int> CountAsync(CancellationToken ct = default)
        {
            await using var conn = await OpenAsync(ct);
            await using var cmd = new NpgsqlCommand("select count(*) from suggestions", conn);
            return Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
        }

        public async Task<bool> DeleteAsync(long id, CancellationToken ct = default)
        {
            await using var conn = await OpenAsync(ct);
            await using var cmd = new NpgsqlCommand("delete from suggestions where id = @id", conn);
            cmd.Parameters.AddWithValue("id", id);
            return await cmd.ExecuteNonQueryAsync(ct) > 0;
        }

        public async Task DeleteByAccountAsync(string accountId, CancellationToken ct = default)
        {
            await using var conn = await OpenAsync(ct);
            await using var cmd = new NpgsqlCommand("delete from suggestions where account_id = @id", conn);
            cmd.Parameters.AddWithValue("id", accountId ?? "");
            await cmd.ExecuteNonQueryAsync(ct);
        }
    }

    /// <summary>
    /// Grava as sugestões em segundo plano, na ordem em que chegaram (uma sugestão seguida de exclusão da conta
    /// fica apagada). Tenta de novo se o banco falhar.
    /// </summary>
    public sealed class SuggestionWriter : BackgroundService, ISuggestionSink
    {
        private readonly ISuggestionStore store;
        private readonly ILogger<SuggestionWriter> logger;
        private readonly Channel<(Suggestion add, string forget)> queue =
            Channel.CreateUnbounded<(Suggestion, string)>(new UnboundedChannelOptions { SingleReader = true });

        public SuggestionWriter(ISuggestionStore store, ILogger<SuggestionWriter> logger)
        {
            this.store = store;
            this.logger = logger;
        }

        public void Add(Suggestion suggestion) => queue.Writer.TryWrite((suggestion, null));

        public void ForgetAccount(string accountId)
        {
            if (!string.IsNullOrEmpty(accountId)) queue.Writer.TryWrite((null, accountId));
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                (Suggestion add, string forget) op;
                try { op = await queue.Reader.ReadAsync(stoppingToken); }
                catch (OperationCanceledException) { break; }
                await ApplyAsync(op, stoppingToken);
            }
            // Ao desligar: grava o que sobrou.
            while (queue.Reader.TryRead(out var rest)) await ApplyAsync(rest, CancellationToken.None);
        }

        private async Task ApplyAsync((Suggestion add, string forget) op, CancellationToken ct)
        {
            for (int attempt = 1; attempt <= 5; attempt++)
            {
                try
                {
                    if (op.add != null) await store.AddAsync(op.add, ct);
                    else await store.DeleteByAccountAsync(op.forget, ct);
                    return;
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
                catch (Exception e) when (attempt < 5)
                {
                    logger.LogWarning(e, "Falha ao gravar sugestão (tentativa {Attempt})", attempt);
                    try { await Task.Delay(500 * attempt, ct); } catch (OperationCanceledException) { return; }
                }
                catch (Exception e)
                {
                    logger.LogError(e, "Sugestão não foi gravada");
                }
            }
        }
    }

    /// <summary>Planilha das sugestões (CSV que o Excel e o Google Planilhas abrem direto, com acentos).</summary>
    public static class SuggestionCsv
    {
        public static byte[] Build(IEnumerable<Suggestion> list, double utcOffsetHours)
        {
            var sb = new StringBuilder();
            // Excel em português usa ";" para separar colunas.
            sb.Append("Nº;Data (Brasília);Apelido;Conta;Onde;Sugestão\r\n");
            foreach (var s in list)
            {
                sb.Append(s.Id.ToString(CultureInfo.InvariantCulture)).Append(';')
                  .Append(s.CreatedAt.AddHours(utcOffsetHours).ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)).Append(';')
                  .Append(Cell(s.Name)).Append(';')
                  .Append(Cell(s.AccountId)).Append(';')
                  .Append(Cell(PlatformName(s.Platform))).Append(';')
                  .Append(Cell(s.Text)).Append("\r\n");
            }
            var bom = Encoding.UTF8.GetPreamble(); // sem isso o Excel estraga os acentos
            var body = Encoding.UTF8.GetBytes(sb.ToString());
            var all = new byte[bom.Length + body.Length];
            bom.CopyTo(all, 0);
            body.CopyTo(all, bom.Length);
            return all;
        }

        /// <summary>
        /// Uma célula: entre aspas quando precisa e, se começar com = + - @ (fórmula), com um ' na frente, para o
        /// Excel mostrar o texto em vez de executar (alguém poderia escrever uma "fórmula" como sugestão).
        /// </summary>
        public static string Cell(string value)
        {
            value ??= "";
            if (value.Length > 0 && "=+-@\t\r".IndexOf(value[0]) >= 0) value = "'" + value;
            bool quote = value.IndexOfAny(new[] { ';', '"', '\n', '\r', ',' }) >= 0;
            return quote ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
        }

        public static string PlatformName(string platform) => platform switch
        {
            "android" => "App Android",
            "ios" => "App iPhone",
            "site-iphone" => "Site no iPhone",
            "site-android" => "Site no Android",
            "site-pc" => "Site no computador",
            "pc" => "Computador",
            _ => "Outro"
        };
    }
}
