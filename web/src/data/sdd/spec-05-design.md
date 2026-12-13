## Architecture

A background job in the wiki server writes a backup to an S3 compatible bucket. A backup is
one archive with every Markdown file, attachments and a JSON dump of users, spaces and history.

~~~text
s3://<bucket>/<prefix>/2026-12-14T02-00/
  manifest.json      files, sizes, sha256
  content.tar.zst    Markdown and attachments
  meta.json.zst      users, spaces, versions, audit
~~~

## Schedule and retention

| Setting | Default |
| --- | --- |
| schedule | every day at 02:00 |
| keep daily | 30 days |
| keep monthly | 12 months |

## Security

- Access key and secret are stored on the server, never shown again after saving.
- Archives are encrypted on the server before upload.
- Passwords are stored as hashes; a restore keeps them.
