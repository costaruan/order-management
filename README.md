# Order Management

Order Management REST API built with C# and ASP.NET Core Minimal APIs. Manage order items and track orders from creation through payment, shipping, delivery, or cancellation. Designed with Clean Architecture and Domain-Driven Design (DDD).

## 1. Understand the theoretical foundations

### 1.1 Richardson Maturity Model (RMM)

| Level | Concept                          | Example                                            |
| ----- | -------------------------------- | -------------------------------------------------- |
| 0     | Remote procedure calls over HTTP | `POST /api`                                        |
| 1     | Resource identification          | `POST /orders/123`                                 |
| 2     | HTTP method semantics            | `GET /orders/123`                                  |
| 3     | Hypermedia-driven interactions   | Discover available operations through the response |

### 1.2. Roy Fielding's REST constraints

REST defines six architectural constraints.

| Constraint        | Practical application                                                           |
| ----------------- | ------------------------------------------------------------------------------- |
| Client-Server     | Separate client responsibilities from server responsibilities.                  |
| Stateless         | Each request contains the information necessary to process it.                  |
| Cacheable         | Responses explicitly or implicitly define their cacheability.                   |
| Uniform Interface | Resources are accessed through standardized interaction semantics.              |
| Layered System    | Clients need not know whether they communicate directly with the origin server. |
| Code on Demand    | Optional execution of code transferred from the server.                         |

The Uniform Interface constraint is further divided into four requirements:

- Identification of resources.
- Manipulation of resources through representations.
- Self-descriptive messages.
- Hypermedia as the Engine of Application State (HATEOAS).

## 2. Design resources — RMM Level 1

REST is resource-oriented rather than procedure-oriented.

Identify resources independently of database tables, classes, and application methods.

### 2.1. Resource identification

| Resource              | URI                                |
| --------------------- | ---------------------------------- |
| API entry point       | `/`                                |
| Orders collection     | `/orders`                          |
| Individual order      | `/orders/{orderId}`                |
| Order items           | `/orders/{orderId}/items`          |
| Individual order item | `/orders/{orderId}/items/{itemId}` |
| Order confirmation    | `/orders/{orderId}/confirmation`   |
| Order cancellation    | `/orders/{orderId}/cancellation`   |
| Order shipment        | `/orders/{orderId}/shipment`       |
| Order delivery        | `/orders/{orderId}/delivery`       |

### 2.2 URI design conventions

Prefer resource-oriented URIs.

| Avoid               | Prefer                         |
| ------------------- | ------------------------------ |
| `/getOrders`        | `GET /orders`                  |
| `/getOrderById/123` | `GET /orders/123`              |
| `/createOrder`      | `POST /orders`                 |
| `/updateOrder/123`  | `PUT /orders/123`              |
| `/deleteOrder/123`  | `DELETE /orders/123`           |
| `/cancelOrder/123`  | `PUT /orders/123/cancellation` |

Use lowercase names, consistent collection naming, and meaningful resource relationships.

## 3. Apply HTTP semantics — RMM Level 2

Implement the HTTP specification, particularly [RFC 9110](https://www.rfc-editor.org/rfc/rfc9110.html)

### 3.1. HTTP methods

| Method    | Purpose                                                   | Safe | Idempotent     |
| --------- | --------------------------------------------------------- | ---- | -------------- |
| `GET`     | Retrieve a representation                                 | Yes  | Yes            |
| `HEAD`    | Retrieve response metadata                                | Yes  | Yes            |
| `POST`    | Process a representation or create a subordinate resource | No   | No             |
| `PUT`     | Create or replace a resource at a known URI               | No   | Yes            |
| `PATCH`   | Partially modify a resource                               | No   | Not guaranteed |
| `DELETE`  | Remove a resource's association with its URI              | No   | Yes            |
| `OPTIONS` | Retrieve communication options                            | Yes  | Yes            |

> Idempotency refers to the intended server-side effect, not necessarily identical responses.

### 3.2. HTTP status codes

| Status                       | Description                                |
| ---------------------------- | ------------------------------------------ |
| `200 OK`                     | Successful request                         |
| `201 Created`                | Resource created                           |
| `202 Accepted`               | Accepted for asynchronous processing       |
| `204 No Content`             | Successful request without a response body |
| `304 Not Modified`           | Cached representation remains valid        |
| `400 Bad Request`            | Invalid request                            |
| `401 Unauthorized`           | Authentication required or invalid         |
| `403 Forbidden`              | Access denied                              |
| `404 Not Found`              | Resource not found                         |
| `405 Method Not Allowed`     | Unsupported method for the resource        |
| `406 Not Acceptable`         | Unsupported response representation        |
| `409 Conflict`               | Conflict with current resource state       |
| `412 Precondition Failed`    | Conditional request failed                 |
| `415 Unsupported Media Type` | Unsupported request media type             |
| `422 Unprocessable Content`  | Semantically invalid content               |
| `428 Precondition Required`  | Required conditional header missing        |
| `429 Too Many Requests`      | Rate limit exceeded                        |
| `500 Internal Server Error`  | Unexpected server failure                  |
| `503 Service Unavailable`    | Temporarily unavailable service            |

### 3.3. Define the endpoint contract

| Method   | Resource                    | Success      |
| -------- | --------------------------- | ------------ |
| `GET`    | `/orders`                   | `200`        |
| `POST`   | `/orders`                   | `201`        |
| `GET`    | `/orders/{id}`              | `200`        |
| `PUT`    | `/orders/{id}`              | `200`, `204` |
| `PATCH`  | `/orders/{id}`              | `200`, `204` |
| `DELETE` | `/orders/{id}`              | `204`        |
| `GET`    | `/orders/{id}/items`        | `200`        |
| `POST`   | `/orders/{id}/items`        | `201`        |
| `PUT`    | `/orders/{id}/confirmation` | `201`, `204` |
| `PUT`    | `/orders/{id}/cancellation` | `201`, `204` |
| `PUT`    | `/orders/{id}/shipment`     | `201`, `204` |
| `PUT`    | `/orders/{id}/delivery`     | `201`, `204` |

Using `PUT` for the cancellation resource, for example, allows repeated identical cancellation requests without repeatedly performing the business operation.

## 4. Implement HATEOAS — RMM Level 3

Hypermedia as the Engine of Application State is the most important differentiator between a conventional resource-oriented HTTP API and a fully hypermedia-driven REST API.

The client discovers available interactions through resource representations instead of hardcoding every endpoint.

## List of acronyms

- **HATEOAS**: _Hypermedia as the Engine of Application State_
- **REST**: _Representational State Transfer_
- **URI**: _Uniform Resource Identifier_

## References

- [Roy Thomas Fielding — Architectural Styles and the Design of Network-based Software Architectures](https://ics.uci.edu/~fielding/pubs/dissertation/top.htm)
- [Martin Fowler — Richardson Maturity Model](https://martinfowler.com/articles/richardsonMaturityModel.html)
- [Roy Thomas Fielding — REST APIs must be hypertext-driven](https://roy.gbiv.com/untangled/2008/rest-apis-must-be-hypertext-driven)
