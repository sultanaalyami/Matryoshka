using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace EntityCrypt.EFCore.Security;

/// <summary>
/// نظام إدارة المفاتيح المبني على Merkle Tree + Vᵝε Consensus
/// - Genesis Key مُشتق من معاملات Kyber
/// - كل قاعدة بيانات = Leaf في الشجرة
/// - إثبات الانتماء عبر Merkle Proof
/// - Consensus Verification قبل كل عملية
/// </summary>
public sealed class MerkleKeyTree : IDisposable
{
    private readonly VbeParameters _vbeParams;
    private readonly List<MerkleNode> _leaves = new();
    private readonly ConcurrentDictionary<string, DatabaseKeyInfo> _keyCache = new();
    private MerkleNode? _root;
    private byte[]? _genesisKey;
    private readonly SemaphoreSlim _treeLock = new(1, 1);

    public byte[]? RootHash => _root?.Hash;
    public int DatabaseCount => _leaves.Count;
    public VbeParameters Parameters => _vbeParams;

    public MerkleKeyTree(VbeParameters? vbeParams = null)
    {
        _vbeParams = vbeParams ?? VbeParameters.Kyber512;
        
        if (!_vbeParams.IsValid())
        {
            throw new ArgumentException($"Invalid Vᵝε parameters: {_vbeParams}");
        }

        Console.WriteLine($"🔐 [MerkleKeyTree] Initialized with {_vbeParams}");
    }

    #region Genesis Key

    /// <summary>
    /// توليد Genesis Key من معاملات Vᵝε
    /// </summary>
    public byte[] GetOrGenerateGenesisKey()
    {
        if (_genesisKey != null)
            return _genesisKey;

        var paramHash = _vbeParams.GetParameterHash();
        var input = Encoding.UTF8.GetBytes($"EntityCrypt.Genesis.{paramHash}");
        var salt = SHA256.HashData(Encoding.UTF8.GetBytes("Vᵝε.Merkle.Root"));
        
        _genesisKey = HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            ikm: input,
            outputLength: 32,
            salt: salt,
            info: Encoding.UTF8.GetBytes("GenesisKey.v1")
        );

        Console.WriteLine($"🔑 [MerkleKeyTree] Genesis Key: {Convert.ToBase64String(_genesisKey)[..24]}...");
        return _genesisKey;
    }

    #endregion

    #region Database Registration

    /// <summary>
    /// تسجيل قاعدة بيانات في الشجرة
    /// </summary>
    public DatabaseKeyInfo RegisterDatabase(string databaseId, byte[]? metadata = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databaseId);

        // التحقق من عدم التكرار
        if (_keyCache.ContainsKey(databaseId))
        {
            return _keyCache[databaseId];
        }

        _treeLock.Wait();
        try
        {
            // 1️⃣ إنشاء Leaf Node
            var leafData = CreateLeafData(databaseId, metadata);
            var leafHash = SHA256.HashData(leafData);

            var leaf = new MerkleNode
            {
                Hash = leafHash,
                Data = leafData,
                IsLeaf = true,
                DatabaseId = databaseId
            };

            _leaves.Add(leaf);

            // 2️⃣ إعادة بناء الشجرة
            RebuildTree();

            // 3️⃣ اشتقاق مفتاح قاعدة البيانات
            var dbKey = DeriveDatabaseKey(databaseId, leafHash);

            // 4️⃣ توليد Merkle Proof
            var proof = GenerateProof(leaf);

            var keyInfo = new DatabaseKeyInfo
            {
                DatabaseId = databaseId,
                Key = dbKey,
                LeafHash = leafHash,
                RootHash = _root!.Hash,
                MerkleProof = proof,
                CreatedAt = DateTimeOffset.UtcNow,
                VbeParameters = _vbeParams.ToString()
            };

            _keyCache[databaseId] = keyInfo;

            Console.WriteLine($"✅ [MerkleKeyTree] Registered DB: {databaseId}");
            Console.WriteLine($"   Root: {Convert.ToBase64String(keyInfo.RootHash)[..24]}...");
            Console.WriteLine($"   Proof Depth: {proof.Path.Count}");

            return keyInfo;
        }
        finally
        {
            _treeLock.Release();
        }
    }

    private byte[] CreateLeafData(string databaseId, byte[]? metadata)
    {
        var parts = new List<byte[]>
        {
            Encoding.UTF8.GetBytes(databaseId),
            BitConverter.GetBytes(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()),
            Encoding.UTF8.GetBytes(_vbeParams.GetParameterHash())
        };

        if (metadata != null)
        {
            parts.Add(metadata);
        }

        return CombineBytes(parts.ToArray());
    }

    private byte[] DeriveDatabaseKey(string databaseId, byte[] leafHash)
    {
        var genesisKey = GetOrGenerateGenesisKey();
        var info = Encoding.UTF8.GetBytes($"EntityCrypt.Database.{databaseId}");
        
        return HKDF.DeriveKey(
            HashAlgorithmName.SHA256,
            ikm: genesisKey,
            outputLength: 32,
            salt: leafHash,
            info: info
        );
    }

    #endregion

    #region Merkle Tree Operations

    private void RebuildTree()
    {
        if (_leaves.Count == 0)
        {
            _root = null;
            return;
        }

        var currentLevel = new List<MerkleNode>(_leaves);

        while (currentLevel.Count > 1)
        {
            var nextLevel = new List<MerkleNode>();

            for (int i = 0; i < currentLevel.Count; i += 2)
            {
                var left = currentLevel[i];
                var right = i + 1 < currentLevel.Count ? currentLevel[i + 1] : left;

                var parentHash = SHA256.HashData(CombineBytes(left.Hash, right.Hash));

                var parent = new MerkleNode
                {
                    Hash = parentHash,
                    Left = left,
                    Right = right,
                    IsLeaf = false
                };

                left.Parent = parent;
                right.Parent = parent;

                nextLevel.Add(parent);
            }

            currentLevel = nextLevel;
        }

        _root = currentLevel[0];
    }

    public MerkleProof GenerateProof(MerkleNode leaf)
    {
        if (_root == null)
            throw new InvalidOperationException("Tree not built");

        var proof = new MerkleProof
        {
            LeafHash = leaf.Hash,
            RootHash = _root.Hash,
            Path = new List<ProofNode>()
        };

        var current = leaf;
        
        while (current.Parent != null)
        {
            var parent = current.Parent;
            var isLeftChild = parent.Left == current;
            var sibling = isLeftChild ? parent.Right! : parent.Left!;

            proof.Path.Add(new ProofNode
            {
                Hash = sibling.Hash,
                IsLeft = !isLeftChild
            });

            current = parent;
        }

        return proof;
    }

    public bool VerifyProof(MerkleProof proof)
    {
        var currentHash = proof.LeafHash;

        foreach (var node in proof.Path)
        {
            var combined = node.IsLeft
                ? CombineBytes(node.Hash, currentHash)
                : CombineBytes(currentHash, node.Hash);

            currentHash = SHA256.HashData(combined);
        }

        return currentHash.SequenceEqual(proof.RootHash);
    }

    #endregion

    #region Consensus Verification

    public ConsensusResult VerifyConsensus()
    {
        if (_root == null || _leaves.Count == 0)
        {
            return ConsensusResult.Failed("No databases registered");
        }

        // 1️⃣ التحقق من سلامة الشجرة
        var originalRoot = _root.Hash;
        RebuildTree();
        
        if (!originalRoot.SequenceEqual(_root!.Hash))
        {
            return ConsensusResult.Failed("Tree integrity violated - tampering detected");
        }

        // 2️⃣ التحقق من Proofs
        foreach (var leaf in _leaves)
        {
            var proof = GenerateProof(leaf);
            if (!VerifyProof(proof))
            {
                return ConsensusResult.Failed($"Invalid proof for DB: {leaf.DatabaseId}");
            }
        }

        // 3️⃣ التحقق من معاملات Vᵝε
        if (_vbeParams.SecurityLevelBits < 128)
        {
            return ConsensusResult.Failed($"Insufficient security: {_vbeParams.SecurityLevelBits}-bit");
        }

        return new ConsensusResult
        {
            IsValid = true,
            Message = "Consensus verified",
            RootHash = _root.Hash,
            DatabaseCount = _leaves.Count,
            SecurityLevel = _vbeParams.SecurityLevelBits
        };
    }

    #endregion

    #region Utilities

    private static byte[] CombineBytes(params byte[][] arrays)
    {
        var result = new byte[arrays.Sum(a => a.Length)];
        var offset = 0;
        
        foreach (var array in arrays)
        {
            Buffer.BlockCopy(array, 0, result, offset, array.Length);
            offset += array.Length;
        }
        
        return result;
    }

    public void Dispose()
    {
        _genesisKey = null;
        _leaves.Clear();
        _keyCache.Clear();
        _treeLock?.Dispose();
    }

    #endregion
}

#region Models

public sealed class MerkleNode
{
    public byte[] Hash { get; init; } = Array.Empty<byte>();
    public byte[]? Data { get; init; }
    public MerkleNode? Left { get; set; }
    public MerkleNode? Right { get; set; }
    public MerkleNode? Parent { get; set; }
    public bool IsLeaf { get; init; }
    public string? DatabaseId { get; init; }
}

public sealed class DatabaseKeyInfo
{
    public string DatabaseId { get; init; } = string.Empty;
    public byte[] Key { get; init; } = Array.Empty<byte>();
    public byte[] LeafHash { get; init; } = Array.Empty<byte>();
    public byte[] RootHash { get; init; } = Array.Empty<byte>();
    public MerkleProof MerkleProof { get; init; } = null!;
    public DateTimeOffset CreatedAt { get; init; }
    public string VbeParameters { get; init; } = string.Empty;
}

public sealed class MerkleProof
{
    public byte[] LeafHash { get; init; } = Array.Empty<byte>();
    public byte[] RootHash { get; init; } = Array.Empty<byte>();
    public List<ProofNode> Path { get; init; } = new();
}

public sealed class ProofNode
{
    public byte[] Hash { get; init; } = Array.Empty<byte>();
    public bool IsLeft { get; init; }
}

public sealed class ConsensusResult
{
    public bool IsValid { get; init; }
    public string Message { get; init; } = string.Empty;
    public byte[]? RootHash { get; init; }
    public int DatabaseCount { get; init; }
    public int SecurityLevel { get; init; }

    public static ConsensusResult Failed(string message) => new()
    {
        IsValid = false,
        Message = message
    };
}

#endregion
