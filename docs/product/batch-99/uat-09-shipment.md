# UAT-09 Shipment & Delivery (Batch99 closure)

Purpose: deliverable reaches traceable delivery state. Actor/perm: shipping `shipping.*`. Entry: shipments page. API: draft → ready → handover → delivered + tracking; ShipmentService; records Shipment/TrackingRef/Case history.
Expected: delivery from actual events, never from label creation; portal shows permitted fields. Actual: EXECUTED live (billing-journey 2/2 incl. PDF proof) + portal tracking specs.
