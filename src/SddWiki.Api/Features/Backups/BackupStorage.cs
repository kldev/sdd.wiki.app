using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.AspNetCore.DataProtection;
using SddWiki.Domain.Backups;

namespace SddWiki.Api.Features.Backups;

/// <summary>Protects the S3 secret access key at rest; the key ring is the app's Data Protection keys.</summary>
public sealed class BackupSecretProtector(IDataProtectionProvider provider)
{
    private readonly IDataProtector _protector = provider.CreateProtector("SddWiki.BackupSecretAccessKey");

    public string Protect(string secret) => _protector.Protect(secret);

    public string? Unprotect(string? protectedSecret)
    {
        if (protectedSecret is null)
            return null;
        try
        {
            return _protector.Unprotect(protectedSecret);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }
}

/// <summary>One step of the connection test on the Backups screen.</summary>
public sealed record StorageCheck(string Step, bool Ok, string? Detail);

/// <summary>Talks to the S3 bucket of the settings (AWS, RustFS, MinIO, R2 - anything that speaks S3).</summary>
public sealed class BackupStorage(BackupSecretProtector secrets)
{
    public AmazonS3Client ClientFor(BackupSettings settings)
    {
        var secret = secrets.Unprotect(settings.ProtectedSecret)
            ?? throw new InvalidOperationException(
                "The saved secret access key cannot be read (were the app's keys replaced?): save it again."
            );
        var config = new AmazonS3Config
        {
            ServiceURL = settings.Endpoint,
            ForcePathStyle = settings.PathStyle,
            AuthenticationRegion = settings.Region,
            // storage other than AWS does not know every checksum algorithm
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
            Timeout = TimeSpan.FromMinutes(10),
        };
        return new AmazonS3Client(new BasicAWSCredentials(settings.AccessKeyId, secret), config);
    }

    public async Task UploadAsync(BackupSettings settings, string key, string filePath, CancellationToken ct)
    {
        using var s3 = ClientFor(settings);
        await s3.PutObjectAsync(
            new PutObjectRequest
            {
                BucketName = settings.Bucket,
                Key = key,
                FilePath = filePath,
                ContentType = "application/gzip",
            },
            ct
        );
    }

    /// <summary>Copies the object into <paramref name="target"/>.</summary>
    public async Task DownloadAsync(BackupSettings settings, string key, Stream target, CancellationToken ct)
    {
        using var s3 = ClientFor(settings);
        using var response = await s3.GetObjectAsync(settings.Bucket, key, ct);
        await response.ResponseStream.CopyToAsync(target, ct);
    }

    public async Task DeleteAsync(BackupSettings settings, string key, CancellationToken ct)
    {
        using var s3 = ClientFor(settings);
        await s3.DeleteObjectAsync(settings.Bucket, key, ct);
    }

    /// <summary>
    /// Finds the bucket (creates it when missing - handy for a fresh RustFS or MinIO), writes a test object, reads it
    /// back and deletes it. Stops at the first step that fails.
    /// </summary>
    public async Task<List<StorageCheck>> TestAsync(BackupSettings settings, CancellationToken ct)
    {
        var checks = new List<StorageCheck>();
        AmazonS3Client s3;
        try
        {
            s3 = ClientFor(settings);
        }
        catch (InvalidOperationException e)
        {
            return [new StorageCheck("Read the saved secret", false, e.Message)];
        }
        using (s3)
        {
            var key = $"{settings.Prefix}.connection-test-{Guid.NewGuid():N}";
            var body = $"sdd-wiki connection test {DateTimeOffset.UtcNow:O}";
            var watch = Stopwatch.StartNew();
            async Task<bool> Step(string name, Func<Task<string?>> run)
            {
                try
                {
                    checks.Add(new StorageCheck(name, true, await run()));
                    return true;
                }
                catch (Exception e)
                    when (e is AmazonServiceException or HttpRequestException or TaskCanceledException or InvalidDataException)
                {
                    checks.Add(new StorageCheck(name, false, Describe(e)));
                    return false;
                }
            }

            var ok = await Step("Find the bucket", async () =>
                {
                    try
                    {
                        await s3.ListObjectsV2Async(
                            new ListObjectsV2Request
                            {
                                BucketName = settings.Bucket,
                                Prefix = settings.Prefix,
                                MaxKeys = 1,
                            },
                            ct
                        );
                        return null;
                    }
                    catch (AmazonS3Exception e) when (e.ErrorCode == "NoSuchBucket" || e.StatusCode == HttpStatusCode.NotFound)
                    {
                        await s3.PutBucketAsync(new PutBucketRequest { BucketName = settings.Bucket }, ct);
                        return "The bucket did not exist: created it.";
                    }
                }) && await Step("Write a test object", async () =>
                {
                    await s3.PutObjectAsync(
                        new PutObjectRequest
                        {
                            BucketName = settings.Bucket,
                            Key = key,
                            ContentBody = body,
                        },
                        ct
                    );
                    return null;
                }) && await Step("Read it back", async () =>
                {
                    using var response = await s3.GetObjectAsync(settings.Bucket, key, ct);
                    using var reader = new StreamReader(response.ResponseStream);
                    return await reader.ReadToEndAsync(ct) == body
                        ? null
                        : throw new InvalidDataException("The object read back differs from what was written.");
                }) && await Step("Delete the test object", async () =>
                {
                    await s3.DeleteObjectAsync(settings.Bucket, key, ct);
                    return $"The bucket works ({watch.ElapsedMilliseconds} ms for the whole test).";
                });
            _ = ok;
        }
        return checks;
    }

    /// <summary>A short reason for the screen and the backup row, without request ids.</summary>
    public static string Describe(Exception e) =>
        e switch
        {
            AmazonServiceException s => $"{s.ErrorCode ?? s.StatusCode.ToString()}: {s.Message}",
            _ => e.Message,
        };
}
