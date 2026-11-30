using Financeiro.Domain.Entities;
using Financeiro.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace Financeiro.Persistence;

// Mapeamento fiel ao script database/financeiro.sql (nomes de tabela/coluna em snake_case, tipos e índices).
// Os enums são gravados como a letra ("R", "D", "A").
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Conta> Contas => Set<Conta>();
    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Transacao> Transacoes => Set<Transacao>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Usuario>(e =>
        {
            e.ToTable("usuario");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").UseSerialColumn();
            e.Property(x => x.Nome).HasColumnName("nome").HasMaxLength(120).IsRequired();
            e.Property(x => x.Email).HasColumnName("email").HasMaxLength(180).IsRequired();
            e.Property(x => x.SenhaHash).HasColumnName("senha_hash").HasMaxLength(255).IsRequired();
            e.HasIndex(x => x.Email).IsUnique().HasDatabaseName("usuario_email_key");
        });

        modelBuilder.Entity<Conta>(e =>
        {
            e.ToTable("conta");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").UseSerialColumn();
            e.Property(x => x.Descricao).HasColumnName("descricao").HasMaxLength(150).IsRequired();
            e.Property(x => x.SaldoInicial).HasColumnName("saldo_inicial").HasPrecision(12, 2).HasDefaultValue(0m);
            e.Property(x => x.UsuarioId).HasColumnName("usuario_id");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("conta_usuario_fk");
            e.HasIndex(x => x.UsuarioId).HasDatabaseName("idx_conta_usuario");
        });

        modelBuilder.Entity<Categoria>(e =>
        {
            e.ToTable("categoria");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").UseSerialColumn();
            e.Property(x => x.Descricao).HasColumnName("descricao").HasMaxLength(150).IsRequired();
            e.Property(x => x.Tipo).HasColumnName("tipo").HasMaxLength(1).HasConversion<string>()
                .HasDefaultValue(TipoCategoria.A).HasSentinel((TipoCategoria)(-1));
            e.Property(x => x.UsuarioId).HasColumnName("usuario_id");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("categoria_usuario_fk");
            e.HasIndex(x => x.UsuarioId).HasDatabaseName("idx_categoria_usuario");
        });

        modelBuilder.Entity<Transacao>(e =>
        {
            e.ToTable("transacao");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).HasColumnName("id").UseSerialColumn();
            e.Property(x => x.Descricao).HasColumnName("descricao").HasMaxLength(500).IsRequired();
            e.Property(x => x.Valor).HasColumnName("valor").HasPrecision(12, 2);
            e.Property(x => x.Tipo).HasColumnName("tipo").HasMaxLength(1).HasConversion<string>();
            e.Property(x => x.Datatransacao).HasColumnName("datatransacao").HasColumnType("timestamp without time zone");
            e.Property(x => x.TransferenciaId).HasColumnName("transferencia_id").HasMaxLength(64);
            e.Property(x => x.CorrelationId).HasColumnName("correlation_id").HasMaxLength(64);
            e.Property(x => x.ContaId).HasColumnName("conta_id");
            e.Property(x => x.CategoriaId).HasColumnName("categoria_id");
            e.Property(x => x.UsuarioId).HasColumnName("usuario_id");
            e.HasOne(x => x.Conta).WithMany().HasForeignKey(x => x.ContaId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("transacao_conta_fk");
            e.HasOne(x => x.Categoria).WithMany().HasForeignKey(x => x.CategoriaId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("transacao_categoria_fk");
            e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId)
                .OnDelete(DeleteBehavior.NoAction).HasConstraintName("transacao_usuario_fk");
            e.HasIndex(x => new { x.UsuarioId, x.Datatransacao }).HasDatabaseName("idx_transacao_usuario_data");
            e.HasIndex(x => x.ContaId).HasDatabaseName("idx_transacao_conta");
            e.HasIndex(x => x.CategoriaId).HasDatabaseName("idx_transacao_categoria");
            e.HasIndex(x => x.CorrelationId).HasDatabaseName("idx_transacao_correlation");
        });
    }
}
