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
    "/api/contacts/import": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        get?: never;
        put?: never;
        /** Importar em lote, sem aceite (RF-020) */
        post: operations["importContacts"];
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
    "/api/contacts/{contactId}/consent": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        get?: never;
        /** Registrar aceite ou recusa (RF-013) */
        put: operations["setConsent"];
        post?: never;
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/contacts/{contactId}/facts/{factId}": {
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
        /** Confirmar ou corrigir fato (RF-016) */
        patch: operations["correctFact"];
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
    "/api/contacts/{contactId}/messages": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        /** Histórico, do mais novo ao mais antigo */
        get: operations["listMessages"];
        put?: never;
        /** Responder como corretor; assume a conversa */
        post: operations["sendMessage"];
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/contacts/{contactId}/control": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        get?: never;
        /** Assumir ou devolver à IA (RF-007) */
        put: operations["changeControl"];
        post?: never;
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
    "/api/properties": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        /** Listar imóveis */
        get: operations["listProperties"];
        put?: never;
        /** Cadastrar imóvel (RF-015) */
        post: operations["createProperty"];
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/properties/{propertyId}": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        get?: never;
        /** Editar imóvel */
        put: operations["updateProperty"];
        post?: never;
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/faqs": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        /** Listar perguntas frequentes */
        get: operations["listFaqs"];
        put?: never;
        /** Cadastrar pergunta (RF-015) */
        post: operations["createFaq"];
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/faqs/{faqId}": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        get?: never;
        /** Editar pergunta */
        put: operations["updateFaq"];
        post?: never;
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/settings/ai": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        /** Ajustes da IA */
        get: operations["getAiSettings"];
        /** Ligar, desligar e ajustar a IA (RF-007) */
        put: operations["updateAiSettings"];
        post?: never;
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/reactivation/candidates": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        /** Clientes antigos (RF-012) */
        get: operations["listReactivationCandidates"];
        put?: never;
        post?: never;
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/reactivation/template": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        /** Mensagem que os clientes do lote vão receber (RF-012) */
        get: operations["getReactivationTemplate"];
        put?: never;
        post?: never;
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/reactivation/batches": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        get?: never;
        put?: never;
        /** Iniciar lote (RF-012) */
        post: operations["startReactivationBatch"];
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/reactivation/batches/latest": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        /** Andamento do último lote (RF-012) */
        get: operations["getLatestReactivationBatch"];
        put?: never;
        post?: never;
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/exports/contacts": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        /**
         * Exportar os clientes em CSV (RF-025)
         * @description Uma linha por cliente, do cadastro mais novo para o mais antigo. UTF-8 com BOM, ponto e vírgula entre as colunas e datas no horário do corretor. Um texto que a planilha leria como fórmula começa com apóstrofo.
         */
        get: operations["exportContacts"];
        put?: never;
        post?: never;
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/exports/history": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        /**
         * Exportar o histórico dos clientes em CSV (RF-025)
         * @description Uma linha por mensagem, transferência, dado da ficha, aceite, mudança de etapa ou ação, um cliente depois do outro e em ordem de data. UTF-8 com BOM, ponto e vírgula entre as colunas e datas no horário do corretor. Um texto que a planilha leria como fórmula começa com apóstrofo.
         */
        get: operations["exportHistory"];
        put?: never;
        post?: never;
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
        trace?: never;
    };
    "/api/reports/pilot": {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        /** Indicadores do piloto (RF-021) */
        get: operations["getPilotReport"];
        put?: never;
        post?: never;
        delete?: never;
        options?: never;
        head?: never;
        patch?: never;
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
            /** @description Vazio quando a pessoa escreveu pelo WhatsApp sem mostrar o número (ADR-0008). */
            phone: string | null;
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
        HandoffReason: "RequestedHuman" | "Negotiation" | "CreditApproval" | "Complaint" | "SensitiveData" | "MissingInformation" | "Media" | "AiFailure" | "SpendLimit" | "AiDisabled";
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
        ContactImport: {
            contacts: components["schemas"]["ContactCreate"][];
        };
        ImportResult: {
            created: number;
            alreadyExisting: number;
            /** @description Uma frase por linha recusada, com a posição dela na lista */
            invalid: string[];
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
        FactKind: "Interest" | "Region" | "PropertyType" | "PurchaseTimeframe" | "DeclaredIncome" | "FamilyIncome" | "Occupation" | "IncomeType" | "PaysRent" | "FirstProperty" | "Fgts" | "DownPayment";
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
        ConsentChange: {
            /** @enum {string} */
            status: "Granted" | "Revoked";
            /** @description Como o cliente respondeu */
            origin: string;
        };
        FactCorrection: {
            /** @description O mesmo valor confirma; outro valor corrige */
            value: string;
        };
        NextActionCreate: {
            type: components["schemas"]["ActionType"];
            /** Format: date-time */
            dueAt: string;
            note?: string;
        };
        MessagePage: {
            items: components["schemas"]["Message"][];
            nextCursor: string | null;
        };
        Message: {
            /** Format: uuid */
            id: string;
            author: components["schemas"]["Author"];
            type: components["schemas"]["MessageType"];
            body: string | null;
            status: components["schemas"]["MessageStatus"];
            /** Format: date-time */
            sentAt: string;
        };
        /** @enum {string} */
        Author: "Contact" | "Ai" | "Broker";
        /** @enum {string} */
        MessageType: "Text" | "Audio" | "Image" | "Video" | "Document" | "Template" | "Unsupported";
        /** @enum {string} */
        MessageStatus: "Received" | "Queued" | "Sent" | "Delivered" | "Read" | "Failed";
        /** @description O envio por modelo aprovado entra com os modelos. */
        MessageSend: {
            body: string;
        };
        ControlChange: {
            control: components["schemas"]["Control"];
        };
        NextActionUpdate: {
            /** Format: date-time */
            dueAt?: string;
            note?: string;
            status?: components["schemas"]["ActionStatus"];
        };
        PropertyList: {
            items: components["schemas"]["Property"][];
        };
        Property: {
            /** Format: uuid */
            id: string;
            name: string;
            type: string;
            neighborhood: string;
            price: number;
            isAvailable: boolean;
            notes: string | null;
        };
        PropertyInput: {
            name: string;
            type: string;
            neighborhood: string;
            price: number;
            isAvailable: boolean;
            notes?: string;
        };
        FaqList: {
            items: components["schemas"]["Faq"][];
        };
        Faq: {
            /** Format: uuid */
            id: string;
            question: string;
            answer: string;
            isActive: boolean;
        };
        FaqInput: {
            question: string;
            answer: string;
            isActive: boolean;
        };
        /** @description Os outros ajustes entram com a tarefa que usar cada um. */
        AiSettings: {
            isEnabled: boolean;
        };
        CandidatePage: {
            items: components["schemas"]["Candidate"][];
            nextCursor: string | null;
        };
        Candidate: {
            contact: components["schemas"]["Contact"];
            lastTopic: string | null;
            canSend: boolean;
            /** @description Por que não dá para enviar; vazio quando dá */
            obstacle: string | null;
        };
        ReactivationTemplate: {
            /** @description O texto como o cliente vai ler */
            body: string;
        };
        BatchCreate: {
            contactIds: string[];
            /** @description O texto que o corretor leu ao aprovar. Se não for mais o do modelo, o lote é recusado (409) */
            templateBody: string;
        };
        BatchStarted: {
            /** Format: uuid */
            id: string;
        };
        Batch: {
            /** Format: uuid */
            id: string;
            /** @enum {string} */
            status: "Sending" | "Finished" | "Interrupted";
            /** Format: date-time */
            createdAt: string;
            items: components["schemas"]["BatchItem"][];
        };
        BatchItem: {
            contact: components["schemas"]["Contact"];
            /** @enum {string} */
            status: "Waiting" | "Sent" | "NotSent";
            reason: string | null;
        };
        /** @description Desde o começo do uso, só do próprio corretor. As definições são Hipótese (backlog, T-043). Excluir um cliente pode diminuir os números. */
        PilotReport: {
            /** @description Clientes que escreveram depois de receber a mensagem de um lote de retomada. Quem só pediu para parar não conta. */
            reactivatedContacts: number;
            /** @description Quantos deles foram para a etapa Visita depois dessa resposta. */
            visitsFromReactivation: number;
            /** @description Quantos deles foram para a etapa Negociação depois dessa resposta. O sistema não guarda propostas; a etapa Negociação é a que inclui a proposta (RN-015). */
            proposalsFromReactivation: number;
            /** @description Dias, no horário de Fortaleza, em que o corretor escreveu a um cliente ou mudou algo. Só abrir o sistema não conta, e não se sabe se houve lembrete. */
            activeDays: number;
            /** @description Mediana do tempo entre a primeira mensagem de quem procurou o corretor e a primeira resposta enviada, da IA ou do corretor. Quem ainda não teve resposta fica de fora. Nulo quando não há nenhuma. */
            medianFirstResponseSeconds: number | null;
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
        factId: string;
        actionId: string;
        propertyId: string;
        faqId: string;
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
    importContacts: {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        requestBody: {
            content: {
                "application/json": components["schemas"]["ContactImport"];
            };
        };
        responses: {
            /** @description Sucesso */
            200: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["ImportResult"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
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
    setConsent: {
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
                "application/json": components["schemas"]["ConsentChange"];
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
    correctFact: {
        parameters: {
            query?: never;
            header?: never;
            path: {
                contactId: components["parameters"]["contactId"];
                factId: components["parameters"]["factId"];
            };
            cookie?: never;
        };
        requestBody: {
            content: {
                "application/json": components["schemas"]["FactCorrection"];
            };
        };
        responses: {
            /** @description Sucesso */
            200: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["Fact"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
            404: components["responses"]["E404"];
            409: components["responses"]["E409"];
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
            409: components["responses"]["E409"];
        };
    };
    listMessages: {
        parameters: {
            query?: {
                cursor?: components["parameters"]["cursor"];
                limit?: components["parameters"]["limit"];
            };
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
                    "application/json": components["schemas"]["MessagePage"];
                };
            };
            401: components["responses"]["E401"];
            404: components["responses"]["E404"];
        };
    };
    sendMessage: {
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
                "application/json": components["schemas"]["MessageSend"];
            };
        };
        responses: {
            /** @description Sucesso */
            202: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["Message"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
            404: components["responses"]["E404"];
            409: components["responses"]["E409"];
        };
    };
    changeControl: {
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
                "application/json": components["schemas"]["ControlChange"];
            };
        };
        responses: {
            /** @description Sucesso */
            200: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["Conversation"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
            404: components["responses"]["E404"];
            409: components["responses"]["E409"];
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
    listProperties: {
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
                    "application/json": components["schemas"]["PropertyList"];
                };
            };
            401: components["responses"]["E401"];
        };
    };
    createProperty: {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        requestBody: {
            content: {
                "application/json": components["schemas"]["PropertyInput"];
            };
        };
        responses: {
            /** @description Sucesso */
            201: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["Property"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
        };
    };
    updateProperty: {
        parameters: {
            query?: never;
            header?: never;
            path: {
                propertyId: components["parameters"]["propertyId"];
            };
            cookie?: never;
        };
        requestBody: {
            content: {
                "application/json": components["schemas"]["PropertyInput"];
            };
        };
        responses: {
            /** @description Sucesso */
            200: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["Property"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
            404: components["responses"]["E404"];
        };
    };
    listFaqs: {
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
                    "application/json": components["schemas"]["FaqList"];
                };
            };
            401: components["responses"]["E401"];
        };
    };
    createFaq: {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        requestBody: {
            content: {
                "application/json": components["schemas"]["FaqInput"];
            };
        };
        responses: {
            /** @description Sucesso */
            201: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["Faq"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
        };
    };
    updateFaq: {
        parameters: {
            query?: never;
            header?: never;
            path: {
                faqId: components["parameters"]["faqId"];
            };
            cookie?: never;
        };
        requestBody: {
            content: {
                "application/json": components["schemas"]["FaqInput"];
            };
        };
        responses: {
            /** @description Sucesso */
            200: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["Faq"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
            404: components["responses"]["E404"];
        };
    };
    getAiSettings: {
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
                    "application/json": components["schemas"]["AiSettings"];
                };
            };
            401: components["responses"]["E401"];
        };
    };
    updateAiSettings: {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        requestBody: {
            content: {
                "application/json": components["schemas"]["AiSettings"];
            };
        };
        responses: {
            /** @description Sucesso */
            200: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["AiSettings"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
        };
    };
    listReactivationCandidates: {
        parameters: {
            query?: {
                consent?: "Granted" | "Unknown";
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
                    "application/json": components["schemas"]["CandidatePage"];
                };
            };
            401: components["responses"]["E401"];
        };
    };
    getReactivationTemplate: {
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
                    "application/json": components["schemas"]["ReactivationTemplate"];
                };
            };
            401: components["responses"]["E401"];
            /** @description Falta ligar o número do WhatsApp ou ter o modelo aprovado */
            409: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/problem+json": components["schemas"]["Problem"];
                };
            };
        };
    };
    startReactivationBatch: {
        parameters: {
            query?: never;
            header?: never;
            path?: never;
            cookie?: never;
        };
        requestBody: {
            content: {
                "application/json": components["schemas"]["BatchCreate"];
            };
        };
        responses: {
            /** @description Sucesso */
            202: {
                headers: {
                    [name: string]: unknown;
                };
                content: {
                    "application/json": components["schemas"]["BatchStarted"];
                };
            };
            400: components["responses"]["E400"];
            401: components["responses"]["E401"];
            409: components["responses"]["E409"];
        };
    };
    getLatestReactivationBatch: {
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
                    "application/json": components["schemas"]["Batch"];
                };
            };
            /** @description Nenhum lote foi iniciado */
            204: {
                headers: {
                    [name: string]: unknown;
                };
                content?: never;
            };
            401: components["responses"]["E401"];
        };
    };
    exportContacts: {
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
                    /** @description Baixa como clientes.csv */
                    "Content-Disposition"?: string;
                    /** @description Sempre no-store */
                    "Cache-Control"?: string;
                    [name: string]: unknown;
                };
                content: {
                    "text/csv": string;
                };
            };
            401: components["responses"]["E401"];
        };
    };
    exportHistory: {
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
                    /** @description Baixa como historico.csv */
                    "Content-Disposition"?: string;
                    /** @description Sempre no-store */
                    "Cache-Control"?: string;
                    [name: string]: unknown;
                };
                content: {
                    "text/csv": string;
                };
            };
            401: components["responses"]["E401"];
        };
    };
    getPilotReport: {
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
                    "application/json": components["schemas"]["PilotReport"];
                };
            };
            401: components["responses"]["E401"];
        };
    };
}
