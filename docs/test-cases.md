# Test Cases

## Recharge API

| # | Scenario | Expected |
|---|---|---|
| 1 | Airtel amount 100 | SUCCESS / 200 |
| 2 | Jio amount 299 | SUCCESS / 200 |
| 3 | Amount 200 | FAILED / 200 |
| 4 | Amount 300 | PENDING / 202, later SUCCESS via reconciliation |
| 5 | Amount 400 | PENDING / 202, later SUCCESS via status enquiry |
| 6 | Amount 500 | FAILED / 502 |
| 7 | Invalid mobile | 400 |
| 8 | Invalid amount | 400 |
| 9 | Unsupported operator | 400 |
| 10 | Invalid API key | 401 |
| 11 | Same TransactionId twice | Existing transaction returned; one provider request |
| 12 | Two simultaneous same TransactionId requests | One transaction, one provider request |
| 13 | GET transaction by ID | Existing transaction |
| 14 | GET transaction by provider reference | Existing transaction |

## Card import

| # | Scenario | Expected |
|---|---|---|
| 15 | Import sample CSV | Valid rows AVAILABLE |
| 16 | Import 10,000-row CSV | Bulk import completes |
| 17 | Missing CardNumber | Row failure |
| 18 | Missing SerialNumber | Row failure |
| 19 | Invalid operator | Row failure |
| 20 | Invalid denomination | Row failure |
| 21 | Invalid expiry | Row failure |
| 22 | Duplicate CardNumber | Duplicate count + failure record |
| 23 | Duplicate SerialNumber | Duplicate count + failure record |
| 24 | Upload exact same file twice | Second upload rejected |

## Card usage

| # | Scenario | Expected |
|---|---|---|
| 25 | AVAILABLE card redemption succeeds | USED |
| 26 | Recharge fails | Card returns AVAILABLE |
| 27 | Recharge becomes PENDING | Card remains RESERVED until reconciliation |
| 28 | PENDING later SUCCESS | Card becomes USED |
| 29 | PENDING later FAILED | Card becomes AVAILABLE |
| 30 | Two simultaneous redemption requests | Only one reserves card |
