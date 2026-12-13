## Architecture

The courier app (Kotlin, Jetpack Compose) talks to one API (Spring Boot 4). The API owns the
route, the stops and the proof of delivery. Photos go to object storage, the API keeps the key.

| Part | Technology | Notes |
| --- | --- | --- |
| Mobile app | Kotlin, Compose, Room | offline queue, see ADR 0003 |
| API | Spring Boot 4, Java 25 | REST, OpenAPI |
| Database | PostgreSQL 18 | routes, stops, confirmations |
| Files | S3 bucket | photos, 90 days |

## Data model

~~~text
route (id, courier_id, day, status)
stop (id, route_id, position, address, window_from, window_to)
confirmation (id, stop_id, kind, photo_key, signed_by, at, idempotency_key)
~~~

## API

| Method | Path | Requirement |
| --- | --- | --- |
| GET | `/api/routes/today` | R1 |
| POST | `/api/stops/{id}/confirmations` | R2, R3 |
| POST | `/api/stops/{id}/failed` | R4 |

## Decisions

- Offline queue on the device - [ADR 0003](#/docs?path=ord/decisions/0003-offline-queue.md).
- Probes and resources follow the [handbook](#/docs?path=hb/kubernetes/probes.md).
