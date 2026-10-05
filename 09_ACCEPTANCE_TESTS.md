# Acceptance Test Scenarios

## Authentication
1. Valid user can login.
2. Invalid password is rejected.
3. Inactive user cannot login.
4. Unauthorized endpoint returns 403.
5. Expired/invalid JWT is rejected.

## IN Request
1. Employee creates draft.
2. Multiple material items can be added.
3. Submit moves status to PENDING_CHECK.
4. QR is generated.
5. Stock remains unchanged.

## Checker
1. Pending request appears.
2. Checker enters actual quantity.
3. Accepted request becomes CHECKED.
4. Rejected request becomes REJECTED_CHECK.
5. Stock remains unchanged.

## Manager
1. Only CHECKED request appears.
2. Approve moves request to READY_FOR_GATE.
3. Reject moves request to REJECTED_APPROVAL.
4. Rejected request cannot be completed at gate.

## Gate
1. Valid QR finds request.
2. Manual request number finds same request.
3. Unapproved request cannot be completed.
4. Already completed request cannot be completed again.
5. Wrong IN/OUT action is rejected.
6. Successful confirmation creates gate transaction.

## Inventory
1. IN adds actual confirmed quantity.
2. OUT subtracts actual confirmed quantity.
3. OUT greater than stock is rejected.
4. Inventory transaction is created for each completed movement.
5. Current stock equals expected balance.
6. Adjustment requires permission and reason.

## Audit
For important actions record:
- who
- what
- which entity
- when
- old/new value where appropriate

## Mobile
Test:
- Chrome Android
- Safari iPhone where available
- responsive request form
- QR camera permission
- gate confirmation
- portrait mode
- slow network/error state

## Idempotency
Double-clicking Confirm or repeating the same request must not create duplicate inventory movements.
