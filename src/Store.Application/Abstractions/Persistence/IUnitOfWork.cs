namespace Store.Application.Abstractions.Persistence;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Executa a operação dentro de uma transação de banco explícita. Usado pelo
    /// fluxo de reserva de estoque, onde o lock pessimista (SELECT ... FOR UPDATE)
    /// e o INSERT da reserva precisam ser atômicos para evitar oversell.
    /// </summary>
    Task<T> ExecuteInTransactionAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken);

    /// <summary>
    /// Descarta mudanças ainda não persistidas e limpa o change tracker. Usado para
    /// recuperar o contexto após uma falha de SaveChanges em processamento por item
    /// (ex.: detecção de alertas — um item ruim não derruba o lote). ADR-041.
    /// </summary>
    void DiscardChanges();
}
