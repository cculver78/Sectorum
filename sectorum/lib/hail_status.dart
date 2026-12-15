import 'package:sectorum/protocol_codes.dart';

const Duration hailReplyTimeout = Duration(seconds: 25);
const String hailReplyTimeoutMessage = 'No response received. The channel is available again.';

String hailSendFailureMessage(String result) {
  switch (result) {
    case ProtocolCodes.AI_HAIL_UNAVAILABLE:
      return 'NPC hail service is currently unavailable.';
    case ProtocolCodes.AI_HAIL_RATE_LIMITED:
      return 'Hail frequency is recharging. Try again shortly.';
    case ProtocolCodes.AI_HAIL_BUSY:
      return 'Subspace network is busy. Try again shortly.';
    default:
      return 'Unable to send hail. Verify the target is still in this sector.';
  }
}
