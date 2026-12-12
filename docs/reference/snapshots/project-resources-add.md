# project-resources-add

Source: https://learn.microsoft.com/en-us/office/vba/api/project.resources.add

Resolved URL: https://learn.microsoft.com/en-us/office/vba/api/project.resources.add

Retrieved (UTC): 2026-12-12T01:15:49.722744+00:00

Local reading snapshot; consult the source for authoritative formatting and updates.

---

---
title: Resources.Add method (Project) | Microsoft Learn
description: Project VBA reference
canonicalUrl: https://learn.microsoft.com/en-us/office/vba/api/project.resources.add
updated_at: 2024-01-24T18:50:00.0000000Z
platformId: 10e0e6d5-0363-ecbb-605a-2aeb9fc4414e
---

# Resources.Add method (Project)

Adds a **Resource** object to a **Resources** collection.

## Syntax

*expression*.**Add** (*Name*, *Before*)

*expression* A variable that represents a 'Resources' object.

## Parameters

| Name | Required/Optional | Data type | Description |
| --- | --- | --- | --- |
| *Name* | Optional | **String** | The name of the new resource. The default value is an empty string (""). |
| *Before* | Optional | **Long** | The position of the resource in its containing collection. The default value is the position of the last item in the collection. |

## Return value

**Resource**
