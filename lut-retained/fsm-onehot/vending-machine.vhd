-- Ejerce: FSM Moore de 7 estados (tipo enumerado) de una maquina expendedora: monedas de 5 y 10, precio 25, entrega y cambio.
library ieee;
use ieee.std_logic_1164.all;

entity fo_vending is
  port (
    clk      : in  std_logic;
    rst      : in  std_logic;
    coin5    : in  std_logic;
    coin10   : in  std_logic;
    dispense : out std_logic;
    change5  : out std_logic;
    credit   : out std_logic_vector(4 downto 0)
  );
end entity fo_vending;

architecture rtl of fo_vending is
  type state_t is (C0, C5, C10, C15, C20, VEND, VEND_CHANGE);
  signal state : state_t := C0;
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if rst = '1' then
        state <= C0;
      else
        case state is
          when C0 =>
            if coin10 = '1' then state <= C10; elsif coin5 = '1' then state <= C5; end if;
          when C5 =>
            if coin10 = '1' then state <= C15; elsif coin5 = '1' then state <= C10; end if;
          when C10 =>
            if coin10 = '1' then state <= C20; elsif coin5 = '1' then state <= C15; end if;
          when C15 =>
            if coin10 = '1' then state <= VEND; elsif coin5 = '1' then state <= C20; end if;
          when C20 =>
            if coin10 = '1' then state <= VEND_CHANGE; elsif coin5 = '1' then state <= VEND; end if;
          when VEND | VEND_CHANGE =>
            state <= C0;
        end case;
      end if;
    end if;
  end process;

  dispense <= '1' when state = VEND or state = VEND_CHANGE else '0';
  change5  <= '1' when state = VEND_CHANGE else '0';

  with state select credit <=
    "00101" when C5,
    "01010" when C10,
    "01111" when C15,
    "10100" when C20,
    "00000" when others;
end architecture rtl;
