Feature: SCADA HMI Water Tank Operator Dashboard
  As a plant operator
  I want to monitor live tank telemetry, operate controls, view PLC alarms, log history, and back up SQLite data
  So that the water tank process can be supervised reliably from the WPF HMI

  Scenario: Start and stop the water tank machine
    Given the HMI dashboard is connected to the PLC with machine state "Stopped"
    When the operator toggles the machine start-stop control
    Then the PLC receives a machine run command of true
    When the PLC reports machine state "Running"
    Then the machine tile displays running state and disables start
    When the operator toggles the machine start-stop control
    Then the PLC receives a machine run command of false
    When the PLC reports machine state "Stopped"
    Then the machine tile displays stopped state and enables start

  Scenario: Adjust fill valve slider and turn fill OFF
    Given the HMI dashboard is connected to the PLC with machine state "Running"
    When the operator sets the fill valve slider to 65
    And the fill valve command flushes to the PLC
    Then the PLC receives a fill valve setpoint of 65
    When the operator presses the fill valve OFF button
    Then the fill valve setpoint resets to 0 immediately
    And the PLC receives a fill valve setpoint of 0

  Scenario: Adjust drain valve slider and turn drain OFF
    Given the HMI dashboard is connected to the PLC with machine state "Running"
    When the operator sets the drain valve slider to 40
    And the drain valve command flushes to the PLC
    Then the PLC receives a drain valve setpoint of 40
    When the operator presses the drain valve OFF button
    Then the drain valve setpoint resets to 0 immediately
    And the PLC receives a drain valve setpoint of 0

  Scenario: Update the high-level alarm threshold
    Given the HMI dashboard is connected to the PLC with machine state "Stopped"
    When the PLC adopts an alarm threshold of 80.0 percent
    Then the alarm tile adopts a threshold of 80.0 percent without sending a write
    When the operator changes the alarm threshold to 92.5 percent
    And the alarm threshold command flushes to the PLC
    Then the PLC receives an alarm threshold setpoint of 92.5

  Scenario: Display PLC high-level alarm without local threshold calculation
    Given the HMI dashboard is connected to the PLC with machine state "Running"
    When the PLC reports tank level 95.0 percent at threshold 50.0 percent with alarm "Normal"
    Then the alarm tile shows normal status without an active alarm
    When the PLC reports tank level 45.0 percent at threshold 80.0 percent with alarm "HighLevelAlarm"
    Then the alarm tile shows an active high-level alarm

  Scenario: Display PLC tank fault and reset start capability
    Given the HMI dashboard is connected to the PLC with machine state "Running"
    When the PLC reports tank fault with machine state "Fault"
    Then the alarm tile shows an active tank fault
    And the machine tile resets running state and locks start

  Scenario: Display live tank level and trend updates
    Given the HMI dashboard is connected to the PLC with machine state "Running"
    When the PLC publishes live tank level 73.4 percent and rate of change 2.1 percent per second
    Then the tank level tile displays 73.4 percent
    And the trend tiles record the live tank level 73.4 and rate of change 2.1

  Scenario: Log historical tank snapshots every 10 seconds
    Given the HMI dashboard is connected to the PLC with logging enabled at 10 seconds
    When the PLC publishes tank level 54.0, fill 25.0, drain 10.0, fault false, alarm true
    And 10 seconds elapse on the logging clock
    Then the SQLite tank history contains 1 row with level 54.0, fill 25.0, drain 10.0, fault false, and alarm true

  Scenario: Surface PLC communication failure gracefully
    Given the PLC endpoint is unreachable
    When the dashboard initializes
    Then the dashboard reports a disconnected alert status
    When a connected machine command fails due to Modbus communication loss
    Then the machine tile displays the communication error without crashing

  Scenario: Export a consistent SQLite database backup while logging runs
    Given the HMI dashboard is connected to the PLC with logging enabled at 10 seconds
    When the PLC publishes tank level 61.5, fill 30.0, drain 5.0, fault false, alarm false
    And 10 seconds elapse on the logging clock
    And the operator exports a database backup from Settings
    Then the Settings dialog reports backup export success
    And the exported SQLite backup file exists and contains 1 logged row at level 61.5
