---
title: Requests and limits
author: 5
updated: 2026-10-12T16:30
version: 2
tags: kubernetes
summary: Set memory limits, be careful with CPU limits.
---
## Rule of thumb

- Memory: request = limit. A pod over its limit is killed.
- CPU: set a request, leave the limit off unless you need hard isolation.
