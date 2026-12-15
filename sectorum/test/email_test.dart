import 'package:flutter_test/flutter_test.dart';
import 'package:sectorum/models/email.dart';

void main() {
  test('reply subject adds a single prefix to a new conversation', () {
    Email email = Email()..subject = 'Fighters';

    expect(email.replySubject, 'RE: Fighters');
  });

  test('reply subject collapses repeated prefixes regardless of case', () {
    Email email = Email()..subject = 'RE: Re: re: Fighters';

    expect(email.replySubject, 'RE: Fighters');
  });
}
