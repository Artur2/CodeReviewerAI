using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using CodeReviewerAI.Data;
using Microsoft.Extensions.VectorData;

namespace CodeReviewerAI;

public class ReviewSearchService(VectorStoreCollection<Guid, IssuePart> collection)
{
    public async Task IndexAsync(string filePath, string code)
    {
        await collection.EnsureCollectionExistsAsync();

        await collection.UpsertAsync(new IssuePart()
        {
            Id = DeterministicGuid(filePath),
            FilePath = filePath,
            Content = code
        });
    }

    public async Task<(IssuePart, double)[]> SearchAsync(string code)
    {
        var results = new List<(IssuePart, double)>(5);

        await foreach (var item in collection.SearchAsync(code, top: 5))
        {
            results.Add((item.Record, item.Score ?? 0));
        }

        return results.ToArray();
    }

    public Guid DeterministicGuid(string filePath)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(filePath));
        return new Guid(hash.AsSpan(0, 16));
    }
}