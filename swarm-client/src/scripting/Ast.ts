export interface SourceLocation {
  line: number;
  column: number;
  endLine?: number;
  endColumn?: number;
  source?: string;
}

export type ScriptPrimitive = number | string | boolean | null;
export type ScriptValue =
  | ScriptPrimitive
  | ScriptValue[]
  | { [key: string]: ScriptValue };

export type BinaryOperator =
  | '+'
  | '-'
  | '*'
  | '/'
  | '%'
  | '=='
  | '!='
  | '<'
  | '<='
  | '>'
  | '>='
  | 'and'
  | 'or';

export type UnaryOperator = '-' | 'not';

export interface BaseNode {
  type: string;
  loc?: SourceLocation;
  nodeId?: string;
}

// Expressions
export interface NumberLiteral extends BaseNode {
  type: 'NumberLiteral';
  value: number;
}

export interface StringLiteral extends BaseNode {
  type: 'StringLiteral';
  value: string;
}

export interface BooleanLiteral extends BaseNode {
  type: 'BooleanLiteral';
  value: boolean;
}

export interface NullLiteral extends BaseNode {
  type: 'NullLiteral';
  value: null;
}

export interface ListLiteral extends BaseNode {
  type: 'ListLiteral';
  elements: Expression[];
}

export type Literal = NumberLiteral | StringLiteral | BooleanLiteral | NullLiteral | ListLiteral;

export interface Identifier extends BaseNode {
  type: 'Identifier';
  name: string;
}

export interface BinaryExpression extends BaseNode {
  type: 'BinaryExpression';
  operator: BinaryOperator;
  left: Expression;
  right: Expression;
}

export interface UnaryExpression extends BaseNode {
  type: 'UnaryExpression';
  operator: UnaryOperator;
  argument: Expression;
}

export interface CallExpression extends BaseNode {
  type: 'CallExpression';
  callee: string;
  args: Expression[];
}

export interface PropertyAccessExpression extends BaseNode {
  type: 'PropertyAccessExpression';
  object: Expression;
  property: string;
}

export interface IndexAccessExpression extends BaseNode {
  type: 'IndexAccessExpression';
  object: Expression;
  index: Expression;
}

export type Expression =
  | Literal
  | Identifier
  | BinaryExpression
  | UnaryExpression
  | CallExpression
  | PropertyAccessExpression
  | IndexAccessExpression;

// Statements
export interface BlockStatement extends BaseNode {
  type: 'BlockStatement';
  body: Statement[];
}

export interface LetStatement extends BaseNode {
  type: 'LetStatement';
  name: string;
  init: Expression;
}

export interface AssignmentStatement extends BaseNode {
  type: 'AssignmentStatement';
  name: string;
  value: Expression;
}

export interface IfStatement extends BaseNode {
  type: 'IfStatement';
  test: Expression;
  consequent: BlockStatement;
  alternate?: BlockStatement | IfStatement;
}

export interface ForStatement extends BaseNode {
  type: 'ForStatement';
  variable: string;
  iterable: Expression;
  body: BlockStatement;
}

export interface WhileStatement extends BaseNode {
  type: 'WhileStatement';
  test: Expression;
  body: BlockStatement;
}

export interface PrintStatement extends BaseNode {
  type: 'PrintStatement';
  expression: Expression;
}

export interface SleepStatement extends BaseNode {
  type: 'SleepStatement';
  durationExpr: Expression;
}

export interface StopStatement extends BaseNode {
  type: 'StopStatement';
}

export interface CommandStatement extends BaseNode {
  type: 'CommandStatement';
  command: string;
  args: Expression[];
}

export type NotificationSeverity = 'info' | 'warning' | 'critical';

export interface NotifyStatement extends BaseNode {
  type: 'NotifyStatement';
  severity: NotificationSeverity;
  message: Expression;
}

export interface ExpressionStatement extends BaseNode {
  type: 'ExpressionStatement';
  expression: Expression;
}

export interface EventHandlerStatement extends BaseNode {
  type: 'EventHandlerStatement';
  eventName: string;
  condition?: Expression;
  cooldownMs?: number;
  body: BlockStatement;
}

export interface FunctionDeclaration extends BaseNode {
  type: 'FunctionDeclaration';
  name: string;
  params: string[];
  body: BlockStatement;
}

export interface ReturnStatement extends BaseNode {
  type: 'ReturnStatement';
  argument?: Expression;
}

export interface ImportStatement extends BaseNode {
  type: 'ImportStatement';
  moduleName: string;
}

export type Statement =
  | BlockStatement
  | LetStatement
  | AssignmentStatement
  | IfStatement
  | ForStatement
  | WhileStatement
  | PrintStatement
  | SleepStatement
  | StopStatement
  | CommandStatement
  | ExpressionStatement
  | NotifyStatement
  | EventHandlerStatement
  | FunctionDeclaration
  | ReturnStatement
  | ImportStatement;

export interface Program extends BaseNode {
  type: 'Program';
  body: Statement[];
}
