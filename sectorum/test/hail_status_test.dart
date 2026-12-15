import 'package:flutter_test/flutter_test.dart';
import 'package:sectorum/hail_status.dart';
import 'package:sectorum/protocol_codes.dart';

void main() {
  test('AI hail protocol outcomes match backend presentation messages', () {
    expect(
      hailSendFailureMessage(ProtocolCodes.AI_HAIL_UNAVAILABLE),
      'NPC hail service is currently unavailable.',
    );
    expect(
      hailSendFailureMessage(ProtocolCodes.AI_HAIL_RATE_LIMITED),
      'Hail frequency is recharging. Try again shortly.',
    );
    expect(
      hailSendFailureMessage(ProtocolCodes.AI_HAIL_BUSY),
      'Subspace network is busy. Try again shortly.',
    );
    expect(hailReplyTimeout, const Duration(seconds: 25));
    expect(hailReplyTimeoutMessage, 'No response received. The channel is available again.');
  });
}
