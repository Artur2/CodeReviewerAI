using System;
using Microsoft.Extensions.VectorData;

namespace CodeReviewerAI.Data;

public class IssuePart
{
    [VectorStoreKey] public Guid Id { get; set; }

    [VectorStoreData] public string FilePath { get; set; } = string.Empty;

    [VectorStoreData] public string Content { get; set; } = string.Empty;

    [VectorStoreVector(dimensions: 4096, DistanceFunction = DistanceFunction.CosineSimilarity)]
    public string Embedding => Content ?? string.Empty;
}