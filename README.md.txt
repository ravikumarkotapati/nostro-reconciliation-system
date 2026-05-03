# Nostro Reconciliation System – .NET + IBM MQ + SQL Server

## Overview

This implementation demonstrates a working end-to-end reconciliation system integrating:

- IBM MQ (message ingestion)
- .NET Worker Service (processing)
- SQL Server (persistence)

The solution is fully runnable and includes:
- Transaction handling
- Idempotency
- Retry with exponential backoff
- Circuit breaker
- DLQ / backout queue handling
- Observability (logs + metrics)
- Unit + Integration tests

---

## Architecture Flow

MQ → Worker → Service → Repository → SQL

- MQ messages are consumed with syncpoint
- Processing executed with retry + circuit breaker
- SQL stored procedure ensures idempotency
- Success → Commit
- Failure → DLQ / Backout

---

## 1. Working .NET Implementation

✔ IBM MQ Consumer implemented using `IBM.WMQ`  
✔ SQL Server integration via `SqlClient`  
✔ Transaction handling using SQL transactions  
✔ Deadlock retry using Polly (error 1205)  
✔ Idempotency via unique index on MessageId  
✔ Structured logging using Serilog  
✔ Clean DI using scoped + singleton separation  

---

## 2. Database Setup

Run:

```bash
sqlcmd -S localhost,1433 -U sa -P <password> -i scripts/sql/00_full_setup.sql