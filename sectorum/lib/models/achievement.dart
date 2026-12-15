import 'package:sectorum/models/entity.dart';
import 'package:sectorum/utils/json_util.dart';

class Achievement extends Entity {
  String key = '';
  String name = '';

  String current = '';
  String goal = '';
  String progressPct = '';
  bool completed = false;

  Achievement(this.key, this.name);

  int get score => completed ? 1 : 0;
}
