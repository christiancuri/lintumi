import { randomBytes, randomUUID } from "node:crypto";

import type { FastifyInstance, InjectOptions } from "fastify";

import {
  API_PREFIX,
  claimedPairingSchema,
  commandSchema,
  createDeviceKeyPair,
  createPairingResponseSchema,
  sessionSchema,
  toBase64url,
} from "@lintumi/common";
import type {
  Command,
  CreateCommandBody,
  MessageInput,
  Session,
} from "@lintumi/common";

import { Db } from "../src/infra/db.ts";
import { Env } from "../src/infra/env.ts";
import { buildServer } from "../src/infra/server.ts";

export const PASSWORD = "correct horse battery";

export interface Answer {
  status: number;
  body: unknown;
  headers: Record<string, unknown>;
}

let nextAddress = 1;

/** Its own address, so one test's rate limits never reach another. */
export function newAddress(): string {
  const n = nextAddress++;
  return `203.${(n >> 16) & 255}.${(n >> 8) & 255}.${n & 255}`;
}

export class TestApi {
  readonly server: FastifyInstance;
  readonly #dbName: string;

  private constructor(server: FastifyInstance, dbName: string) {
    this.server = server;
    this.#dbName = dbName;
  }

  /** The API on a new, empty database of the local MongoDB. */
  static async start(): Promise<TestApi> {
    const { hostname } = new URL(Env.MONGODB_URI);
    if (!["127.0.0.1", "localhost"].includes(hostname)) {
      throw new Error("Integration tests only run against a local MongoDB");
    }
    const dbName = `lintumi_test_${randomUUID().slice(0, 8)}`;
    await Db.connect(Env.MONGODB_URI, dbName);
    return new TestApi(await buildServer(), dbName);
  }

  async stop(): Promise<void> {
    await this.server.close();
    await Db.dropDatabase(this.#dbName);
    await Db.disconnect();
  }

  async call(
    method: "GET" | "POST" | "PUT" | "DELETE",
    path: string,
    options: {
      as?: Session;
      body?: object | Buffer;
      headers?: Record<string, string>;
      ip?: string;
    } = {},
  ): Promise<Answer> {
    const request: InjectOptions = {
      method,
      url: API_PREFIX + path,
      remoteAddress: options.ip ?? newAddress(),
      headers: {
        ...(options.as && {
          authorization: `Bearer ${options.as.accessToken}`,
        }),
        ...options.headers,
      },
      ...(options.body && { payload: options.body }),
    };
    const response = await this.server.inject(request);
    const isJson = String(response.headers["content-type"]).includes("json");
    return {
      status: response.statusCode,
      headers: response.headers,
      body: isJson ? response.json() : response.rawPayload,
    };
  }

  async register(email = `${randomUUID()}@example.com`): Promise<Session> {
    const answer = await this.call("POST", "/auth/register", {
      body: { email, password: PASSWORD, device: phoneInput() },
    });
    return sessionSchema.parse(answer.body);
  }

  /** Links a browser to the phone's account. */
  async link(phone: Session): Promise<Session> {
    const { id, pollToken } = await this.createPairing();
    await this.call("POST", `/pairings/${id}/approve`, {
      as: phone,
      body: fakeWrap(),
    });
    const claimed = await this.call("POST", `/pairings/${id}/claim`, {
      body: { pollToken },
    });
    return claimedPairingSchema.parse(claimed.body).session;
  }

  async createPairing() {
    const { publicKey } = await createDeviceKeyPair();
    const answer = await this.call("POST", "/pairings", {
      body: { publicKey, kind: "web", name: "Chrome" },
    });
    return {
      ...createPairingResponseSchema.parse(answer.body),
      publicKey,
    };
  }

  async sendCommand(
    as: Session,
    overrides: Partial<CreateCommandBody> = {},
  ): Promise<Command> {
    const answer = await this.call("POST", "/commands", {
      as,
      body: commandInput(overrides),
    });
    return commandSchema.parse(answer.body);
  }
}

export function phoneInput(installId: string = randomUUID()) {
  return { kind: "android", name: "Pixel", installId };
}

export function errorOf(answer: Answer): [number, unknown] {
  const body = answer.body as { error?: { code?: unknown } };
  return [answer.status, body.error?.code];
}

/** Well-formed ciphertexts of nothing: the server cannot tell. */
export function fakeEnvelope(epoch = 1): string {
  const nonce = randomBytes(12).toString("base64url");
  return `v1.${epoch}.${nonce}.${randomBytes(40).toString("base64url")}`;
}

export function fakeWrap() {
  const point = new Uint8Array([4, ...randomBytes(64)]);
  const nonce = randomBytes(12).toString("base64url");
  return {
    publicKey: toBase64url(point),
    wrapped: `${nonce}.${randomBytes(100).toString("base64url")}`,
  };
}

export function messageInput(
  id: string,
  overrides: Partial<MessageInput> = {},
): MessageInput {
  return {
    id,
    conversationId: "conversation",
    direction: "in",
    at: 1_767_225_600_000,
    read: false,
    status: "received",
    payload: fakeEnvelope(),
    ...overrides,
  };
}

export function commandInput(
  overrides: Partial<CreateCommandBody> = {},
): CreateCommandBody {
  return {
    id: randomUUID(),
    type: "send",
    payload: fakeEnvelope(),
    expiresAt: Date.now() + 60_000,
    ...overrides,
  };
}
