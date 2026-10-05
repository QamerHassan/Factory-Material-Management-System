# AI Service Specification

AI is an extension, not the authority for core inventory transactions.

## 1. Stock Forecasting

Input:
- Historical InventoryTransactions
- Material
- Date range
- Optional seasonal information

Output:
- Predicted future quantity/demand
- Confidence if available
- Model/version

The .NET backend can request forecasts from FastAPI.

## 2. Anomaly Detection

Possible signals:
- unusually large OUT
- unusual frequency
- unusual material movement
- repeated rejected requests
- abnormal stock adjustments

AI result:
- anomaly type
- severity
- explanation
- reference entity

AI should never automatically approve/reject a business transaction in phase 1.

## 3. OCR

Input:
- supplier invoice image/PDF

Output:
- supplier
- invoice number
- date
- material names
- quantities
- amounts where readable

OCR output must be treated as extracted data requiring validation.

## 4. AI Assistant

Examples:
- "Show low stock materials."
- "How much steel went OUT this month?"
- "Which materials had unusual movement?"

Assistant should query approved application data through controlled backend APIs.

Do not give the AI direct unrestricted database write access.

## AI Architecture

.NET API
   |
   | authenticated internal call
   v
FastAPI
   |
   +-- Forecasting
   +-- Anomaly Detection
   +-- OCR
   +-- Assistant

Keep AI service stateless where possible.
