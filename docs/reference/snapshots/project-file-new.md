# project-file-new

Source: https://learn.microsoft.com/en-us/office/vba/api/project.application.filenew

Resolved URL: https://learn.microsoft.com/en-us/office/vba/api/project.application.filenew

Retrieved (UTC): 2026-12-12T01:15:49.198840+00:00

Local reading snapshot; consult the source for authoritative formatting and updates.

---

---
title: Application.FileNew method (Project) | Microsoft Learn
description: Project VBA reference
canonicalUrl: https://learn.microsoft.com/en-us/office/vba/api/project.application.filenew
updated_at: 2024-01-24T18:50:00.0000000Z
platformId: 85b8fe7d-bd67-d775-c109-a3075586b41b
---

# Application.FileNew method (Project)

Creates a new project.

## Syntax

*expression*. `FileNew`( `_SummaryInfo_`, `_Template_`, `_FileNewDialog_`, `_FileNewWorkpane_` )

*expression* A variable that represents an **[Application](project.application)** object.

## Parameters

| Name | Required/Optional | Data type | Description |
| --- | --- | --- | --- |
| *SummaryInfo* | Optional | **Boolean** | **True** if the **Project Information** dialog box is displayed when creating the project. The default is equal to the corresponding setting on the **General** tab of the **Options** dialog box. |
| *Template* | Optional | **String** | A path and file name for a template to use when creating the project. If **Template** is omitted, a blank project is created |
| *FileNewDialog* | Optional | **Boolean** | **True** if the **Templates** dialog box is displayed when creating the project. If **Template** is specified, **FileNewDialog** is ignored |
| *FileNewWorkpane* | Optional | **Boolean** | **True** if Project displays the **New Project** workpane before creating a new file. The default value is **False**. |

## Return value

**Boolean**

### Support and feedback

Have questions or feedback about Office VBA or this documentation? Please see [Office VBA support and feedback](../articles/feedback-support) for guidance about the ways you can receive support and provide feedback.
