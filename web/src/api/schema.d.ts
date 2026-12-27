export interface paths {
    "/api/auth/login": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        get?: never;
        put?: never;
        /** Entrar */
        post: operations["login"];
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/auth/logout": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        get?: never;
        put?: never;
        /** Sair */
        post: operations["logout"];
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/auth/me": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        /** Usuário logado */
        get: operations["getSession"];
        put?: never;
        post?: never;
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/day": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        /** Lista do dia (RF-018) */
        get: operations["getDay"];
        put?: never;
        post?: never;
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/contacts": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        /** Listar clientes */
        get: operations["listContacts"];
        put?: never;
        /** Cadastrar cliente (RF-014) */
        post: operations["createContact"];
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/contacts/{contactId}": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        /** Ficha (RF-016) */
        get: operations["getContact"];
        put?: never;
        post?: never;
        /** Excluir os dados do cliente (RF-023) */
        delete: operations["eraseContact"];
        options?: never;
        head?: never;
        /** Editar cliente */
        patch: operations["updateContact"];
        trace?: never;
    };
    "/api/contacts/{contactId}/stage": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        get?: never;
        /** Mudar etapa (RF-017) */
        put: operations["changeStage"];
        post?: never;
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/contacts/{contactId}/next-actions": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        get?: never;
        put?: never;
        /** Criar tarefa ou retomada (RF-010) */
        post: operations["createNextAction"];
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/next-actions/{actionId}": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        get?: never;
        put?: never;
        post?: never;
        delete?: never;
        options?: never;
        head?: never;
        /** Remarcar, concluir ou cancelar */
        patch: operations["updateNextAction"];
        trace?: never;
    };
}
export type webhooks = Record<string, never>;
export interface components {
    schemas: {
        LoginRequest: {
            email: string;
            password: string;
        };
        Session: {
            /** Format: uuid */
            brokerId: string;
            name: string;
            csrfToken: string;
        };
        Problem: {
            type: string;
            title: string;
            status: number;
            detail?: string;
            errors?: components["schemas"]["ProblemErrors"];
            /**
             * Format: uuid
             * @description No telefone repetido (409), o cadastro que já usa o número
             */
            contactId?: string;
        };
        ProblemErrors: {
            [key: string]: string[];
        };
        Day: {
            /** Format: date */
            date: string;
            handoffs: components["schemas"]["DayHandoff"][];
            actions: components["schemas"]["DayAction"][];
        };
        DayHandoff: {
            contact: components["schemas"]["Contact"];
            handoff: components["schemas"]["Handoff"];
        };
        Contact: {
            /** Format: uuid */
            id: string;
            name: string | null;
            phone: string;
            source: string;
            stage: components["schemas"]["Stage"];
            lostReason: string | null;
            consent: components["schemas"]["ConsentStatus"];
            /** Format: date-time */
            lastMessageAt: string | null;
        };
        /** @enum {string} */
        Stage: "New" | "InService" | "Qualified" | "Visit" | "Negotiation" | "Won" | "Lost";
        /** @enum {string} */
        ConsentStatus: "Unknown" | "Granted" | "Revoked";
        Handoff: {
            /** Format: uuid */
            id: string;
            reason: components["schemas"]["HandoffReason"];
            summary: string;
            /** Format: date-time */
            openedAt: string;
        };
        /** @enum {string} */
        HandoffReason: "RequestedHuman" | "Negotiation" | "CreditApproval" | "Complaint" | "SensitiveData" | "MissingInformation" | "Media" | "AiFailure" | "SpendLimit";
        DayAction: {
            contact: components["schemas"]["Contact"];
            action: components["schemas"]["NextAction"];
            isOverdue: boolean;
        };
        NextAction: {
            /** Format: uuid */
            id: string;
            /** Format: uuid */
            contactId: string;
            type: components["schemas"]["ActionType"];
            /** Format: date-time */
            dueAt: string;
            note: string | null;
            status: components["schemas"]["ActionStatus"];
        };
        /** @enum {string} */
        ActionType: "FollowUp" | "BrokerTask";
        /** @enum {string} */
        ActionStatus: "Pending" | "Done" | "Canceled";
        ContactPage: {
            items: components["schemas"]["Contact"][];
            nextCursor: string | null;
        };
        ContactCreate: {
            name: string;
            phone: string;
            source?: string;
        };
        ContactDetail: {
            contact: components["schemas"]["Contact"];
            conversation: components["schemas"]["Conversation"];
            facts: components["schemas"]["Fact"][];
            nextActions: components["schemas"]["NextAction"][];
        };
        Conversation: {
            control: components["schemas"]["Control"];
            /** Format: date-time */
            windowClosesAt: string | null;
            openHandoff: components["schemas"]["Handoff"] | null;
        };
        /** @enum {string} */
        Control: "Ai" | "WaitingBroker" | "Broker";
        Fact: {
            /** Format: uuid */
            id: string;
            kind: components["schemas"]["FactKind"];
            value: string;
            status: components["schemas"]["FactStatus"];
            /** Format: uuid */
            sourceMessageId: string | null;
        };
        /** @enum {string} */
        FactKind: "Interest" | "Region" | "PropertyType" | "PurchaseTimeframe" | "FamilyIncome" | "Occupation" | "IncomeType" | "PaysRent" | "FirstProperty" | "Fgts" | "DownPayment";
        /** @enum {string} */
        FactStatus: "Declared" | "Confirmed" | "Superseded" | "Conflict";
        ContactUpdate: {
            name?: string;
            phone?: string;
            source?: string;
        };
        StageChange: {
            stage: components["schemas"]["Stage"];
            /** @description Obrigatório quando a etapa é Lost */
            lostReason?: string;
        };
        NextActionCreate: {
            type: components["schemas"]["ActionType"];
            /** Format: date-time */
            dueAt: string;
            note?: string;
        };
        NextActionUpdate: {
            /** Format: date-time */
            dueAt?: string;
            note?: string;
            status?: components["schemas"]["ActionStatus"];
        };
    };
    responses: {
        /** @description Dados inválidos */
        E400: {
            headers: {
                [name: string]: unknown;
            };
            content: {
                "application/problem+json": components["schemas"]["Problem"];
            };
        };
        /** @description Sem login ou assinatura inválida */
        E401: {
            headers: {
                [name: string]: unknown;
            };
            content: {
                "application/problem+json": components["schemas"]["Problem"];
            };
        };
        /** @description Muitas tentativas */
        E429: {
            headers: {
                [name: string]: unknown;
            };
            content: {
                "application/problem+json": components["schemas"]["Problem"];
            };
        };
        /** @description Conflito com uma regra ou com o estado atual */
        E409: {
            headers: {
                [name: string]: unknown;
            };
            content: {
                "application/problem+json": components["schemas"]["Problem"];
            };
        };
        /** @description Não encontrado */
        E404: {
            headers: {
                [name: string]: unknown;
            };
            content: {
                "application/problem+json": components["schemas"]["Problem"];
            };
        };
    };
    parameters: {
        search: string;
        stage: components["schemas"]["Stage"];
        cursor: string;
        limit: number;
        contactId: string;
        actionId: string;
    };
    requestBodies: never;
    headers: never;
    pathItems: never;
}
export type $defs = Record<string, never>;
export interface operations {
    login: {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        requestBody: {
            content: {
                "application/json": components["schemas"]["LoginRequest"];
            };
        };
        responses: {
            /** @description Sucesso */
            200: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["Session"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
            429: components["responses"]["E429"];
        };
    };
    logout: {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        requestBody?: never;
        responses: {
            /** @description Sucesso */
            204: {
                headers: {
                    [name: string]: unknown;
                };
                content?: never;
            };
            401: components["responses"]["E401"];
        };
    };
    getSession: {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        requestBody?: never;
        responses: {
            /** @description Sucesso */
            200: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["Session"];
                };
            };
            401: components["responses"]["E401"];
        };
    };
    getDay: {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        requestBody?: never;
        responses: {
            /** @description Sucesso */
            200: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["Day"];
                };
            };
            401: components["responses"]["E401"];
        };
    };
    listContacts: {
        parameters: {
            query?: {
                search?: components["parameters"]["search"];
                stage?: components["parameters"]["stage"];
                cursor?: components["parameters"]["cursor"];
                limit?: components["parameters"]["limit"];
            };
            header?: never;
            path?: never;
            cookie?: never;
        };
        requestBody?: never;
        responses: {
            /** @description Sucesso */
            200: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["ContactPage"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
        };
    };
    createContact: {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        requestBody: {
            content: {
                "application/json": components["schemas"]["ContactCreate"];
            };
        };
        responses: {
            /** @description Sucesso */
            201: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["Contact"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
            409: components["responses"]["E409"];
        };
    };
    getContact: {
        parameters: {
            query?: never;
            header?: never;
            path: {
                contactId: components["parameters"]["contactId"];
            };
            cookie?: never;
        };
        requestBody?: never;
        responses: {
            /** @description Sucesso */
            200: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["ContactDetail"];
                };
            };
            401: components["responses"]["E401"];
            404: components["responses"]["E404"];
        };
    };
    eraseContact: {
        parameters: {
            query?: never;
            header?: never;
            path: {
                contactId: components["parameters"]["contactId"];
            };
            cookie?: never;
        };
        requestBody?: never;
        responses: {
            /** @description Sucesso */
            204: {
                headers: {
                    [name: string]: unknown;
                };
                content?: never;
            };
            401: components["responses"]["E401"];
            404: components["responses"]["E404"];
        };
    };
    updateContact: {
        parameters: {
            query?: never;
            header?: never;
            path: {
                contactId: components["parameters"]["contactId"];
            };
            cookie?: never;
        };
        requestBody: {
            content: {
                "application/json": components["schemas"]["ContactUpdate"];
            };
        };
        responses: {
            /** @description Sucesso */
            200: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["Contact"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
            404: components["responses"]["E404"];
            409: components["responses"]["E409"];
        };
    };
    changeStage: {
        parameters: {
            query?: never;
            header?: never;
            path: {
                contactId: components["parameters"]["contactId"];
            };
            cookie?: never;
        };
        requestBody: {
            content: {
                "application/json": components["schemas"]["StageChange"];
            };
        };
        responses: {
            /** @description Sucesso */
            200: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["Contact"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
            404: components["responses"]["E404"];
        };
    };
    createNextAction: {
        parameters: {
            query?: never;
            header?: never;
            path: {
                contactId: components["parameters"]["contactId"];
            };
            cookie?: never;
        };
        requestBody: {
            content: {
                "application/json": components["schemas"]["NextActionCreate"];
            };
        };
        responses: {
            /** @description Sucesso */
            201: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["NextAction"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
            404: components["responses"]["E404"];
        };
    };
    updateNextAction: {
        parameters: {
            query?: never;
            header?: never;
            path: {
                actionId: components["parameters"]["actionId"];
            };
            cookie?: never;
        };
        requestBody: {
            content: {
                "application/json": components["schemas"]["NextActionUpdate"];
            };
        };
        responses: {
            /** @description Sucesso */
            200: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["NextAction"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
            404: components["responses"]["E404"];
            409: components["responses"]["E409"];
        };
    };
}
